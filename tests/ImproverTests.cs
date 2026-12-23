using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Never runs the real claude: tests.exe starts itself again as a fake one when PROMPTGLASS_FAKE is set.
static class ImproverTests
{
    const string Nasty = "h\u00e9llo \u4f60\u597d \ud83d\ude00 \"quoted\" \\ back\r\nnew line\ttab";
    static readonly string exe = typeof(ImproverTests).Assembly.Location;

    public static void Run()
    {
        string scenario = Environment.GetEnvironmentVariable("PROMPTGLASS_FAKE");
        if (scenario != null) { Fake(scenario); Environment.Exit(scenario == "stderr" ? 1 : 0); }

        string temp = Path.Combine(Path.GetTempPath(), "PromptGlass tests " + Guid.NewGuid().ToString("N"));
        foreach (var name in new[] { "LOCALAPPDATA", "USERPROFILE", "PATH" }) Environment.SetEnvironmentVariable(name, temp + (name == "PATH" ? ";" + Environment.SystemDirectory : ""));
        Directory.CreateDirectory(temp + @"\.local\bin");
        try { Cases(temp); }
        finally { Environment.SetEnvironmentVariable("PROMPTGLASS_FAKE", null); Directory.Delete(temp, true); }
    }

    static void Cases(string temp)
    {
        Tests.Check(Improver.Find() == null, "Find: not installed");
        File.WriteAllText(temp + @"\claude.cmd", "@\"" + exe + "\" %*");
        Tests.Check(Improver.Find() == temp + @"\claude.cmd", "Find: npm install in PATH");

        var seen = new List<string>();
        string final = Ask("echo", Improver.Find(), Nasty, seen, CancellationToken.None);
        Tests.Check(final == "<prompt_to_improve>\n" + Nasty + "\n</prompt_to_improve>", "claude.cmd: text both ways: " + final);

        File.WriteAllText(temp + @"\.local\bin\claude.exe", "");
        Tests.Check(Improver.Find() == temp + @"\.local\bin\claude.exe", "Find: .local\\bin first");

        seen.Clear();
        final = Ask("stream", exe, Nasty, seen, CancellationToken.None);
        Tests.Check(string.Join("|", seen) == "broken|One|One tw\u00f6|One tw\u00f6 \ud83d\ude00", "streaming order: " + string.Join("|", seen));
        Tests.Check(final == "final \u4f60", "final text comes from the result line: " + final);

        string big = string.Concat(Enumerable.Repeat(Nasty + "\n", 200 * 1024 / Nasty.Length));
        Tests.Check(Ask("echo", exe, big, seen, CancellationToken.None) == "<prompt_to_improve>\n" + big + "\n</prompt_to_improve>", "200 KB prompt");

        Tests.Check(Ask("limit", exe, "x", seen, CancellationToken.None) == "ERROR You've hit your session limit \u00b7 resets 3:45pm", "usage limit keeps the reset time");
        Tests.Check(Ask("login", exe, "x", seen, CancellationToken.None) == "ERROR Claude Code is not signed in. Run claude in a terminal and sign in.", "not signed in");
        Tests.Check(Ask("refresh", exe, "x", seen, CancellationToken.None) == "ERROR Claude Code is busy signing in again. Try again in a minute.", "another copy is signing in");
        Tests.Check(Ask("offline", exe, "x", seen, CancellationToken.None) == "ERROR Claude could not be reached. Check your internet connection.", "no internet");
        Tests.Check(Ask("errors", exe, "x", seen, CancellationToken.None) == "ERROR it broke", "errors list");
        Tests.Check(Ask("stderr", exe, "x", seen, CancellationToken.None) == "ERROR error: unknown option '--safe-mode'", "exit code 1 with stderr only");
        Tests.Check(Ask("empty", exe, "x", seen, CancellationToken.None) == "ERROR Claude gave an empty answer. Please try again.", "empty answer");

        CancelLeavesNothing(null);
        Improver.Limit = TimeSpan.FromSeconds(1.5);
        CancelLeavesNothing("ERROR Claude took too long to answer. Please try again.");
        Tests.Check(Ask("slow", exe, "x", seen, CancellationToken.None) == "slow but fine", "the time limit counts from the last sign of life");
        Improver.Limit = TimeSpan.FromMinutes(3);

        using (var cancel = new CancellationTokenSource())
        {
            Environment.SetEnvironmentVariable("PROMPTGLASS_FAKE", "lingers");
            Tests.Check(Outcome(Improver.Run(exe, "x", t => cancel.CancelAfter(500), cancel.Token)) == "finished", "Stop after the answer is in keeps the answer");
        }

        using (var cancel = new CancellationTokenSource())
        {
            cancel.Cancel();
            Tests.Check(Ask("hang", exe, "x", seen, cancel.Token) == "CANCELLED", "cancelled before the start");
        }
        foreach (int ms in new[] { 0, 5, 20, 60 })
            using (var cancel = new CancellationTokenSource())
            {
                var run = Task.Run(() => Ask("hang", exe, "x", new List<string>(), cancel.Token));
                Thread.Sleep(ms);
                cancel.Cancel();
                Tests.Check(run.Wait(3000) && run.Result == "CANCELLED", "cancelled " + ms + " ms after the start");
            }
        Tests.Check(NoneLeft(), "no process left after cancelling during the start");
    }

    // The fake starts a child of its own and hangs. timeoutError null: cancel it; else: let it run into the time limit.
    static void CancelLeavesNothing(string timeoutError)
    {
        using (var cancel = new CancellationTokenSource())
        using (var started = new ManualResetEventSlim())
        {
            int count = 0;
            Environment.SetEnvironmentVariable("PROMPTGLASS_FAKE", "hang");
            var run = Improver.Run(exe, "x", t => { count = OtherCopies(); started.Set(); }, cancel.Token);
            Tests.Check(started.Wait(5000) && count == 2, "the fake and its child run: " + count);
            var clock = Stopwatch.StartNew();
            if (timeoutError == null) cancel.Cancel();
            string outcome = Outcome(run);
            Tests.Check(outcome == (timeoutError ?? "CANCELLED"), "hanging claude: " + outcome);
            Tests.Check(clock.ElapsedMilliseconds < 3000 && NoneLeft(), "hanging claude is gone with its child");
        }
    }

    static int OtherCopies() { return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Count(IsThisExe) - 1; }
    static bool IsThisExe(Process p)
    {
        try { return p.MainModule.FileName.Equals(exe, StringComparison.OrdinalIgnoreCase); }
        catch (Exception) { return false; } // it is just exiting
    }
    static bool NoneLeft() { return SpinWait.SpinUntil(() => { Thread.Sleep(20); return OtherCopies() == 0; }, 2000); }

    static string Ask(string scenario, string claude, string prompt, List<string> seen, CancellationToken cancel)
    {
        Environment.SetEnvironmentVariable("PROMPTGLASS_FAKE", scenario);
        return Outcome(Improver.Run(claude, prompt, seen.Add, cancel));
    }

    static string Outcome(Task<string> run)
    {
        try { return run.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { return "CANCELLED"; }
        catch (Exception e) { return "ERROR " + e.Message; }
    }

    static void Fake(string scenario)
    {
        if (scenario == "child") { Thread.Sleep(20000); return; }
        if (scenario == "stderr") { Console.Error.WriteLine("Warning: something\nerror: unknown option '--safe-mode'\n"); return; }

        var args = Environment.GetCommandLineArgs().Skip(1).ToArray();
        string file = Environment.CurrentDirectory + @"\improve.md";
        if (!args.SequenceEqual(new[] { "-p", "--safe-mode", "--tools", "", "--no-session-persistence", "--system-prompt-file", file, "--output-format", "stream-json", "--include-partial-messages", "--verbose" }) || !File.Exists(file))
        {
            Result("success", true, "bad arguments: " + string.Join(" ", args));
            return;
        }
        if (scenario == "hang")
        {
            Environment.SetEnvironmentVariable("PROMPTGLASS_FAKE", "child");
            using (Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false })) { }
            Delta("text_delta", "text", "started");
            Thread.Sleep(20000);
        }

        // Enough to fill the pipes before the prompt is read.
        Console.Error.Write(new string('e', 100000) + "\nerror: noise\n");
        for (int i = 0; i < 1000; i++) Line(new { type = "system", subtype = "init", padding = new string('p', 100) });
        string input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)).ReadToEnd();

        if (scenario == "refresh") Result("success", true, "Your login expired and another Claude Code process is refreshing it. Retry in a minute, or sign in again.");
        if (scenario == "slow")
        {
            for (int i = 0; i < 5; i++) { Delta("text_delta", "text", "."); Thread.Sleep(600); }
            Result("success", false, "slow but fine");
        }
        if (scenario == "lingers")
        {
            Delta("text_delta", "text", ".");
            Result("success", false, "finished");
            Thread.Sleep(20000);
        }
        if (scenario == "echo") Result("success", false, input);
        if (scenario == "limit") Result("success", true, "You've hit your session limit \u00b7 resets 3:45pm");
        if (scenario == "login") Result("success", true, "Not logged in \u00b7 Please run /login");
        if (scenario == "offline") Result("success", true, "Can't reach the API server \u2014 check your internet or DNS (ENOTFOUND)");
        if (scenario == "empty") Result("success", false, "");
        if (scenario == "errors") Line(new { type = "result", subtype = "error_during_execution", is_error = true, errors = new[] { "it broke" } });
        if (scenario != "stream") return;

        Event(new { type = "message_start" });
        Delta("text_delta", "text", "broken");
        Event(new { type = "message_start" });
        Delta("thinking_delta", "thinking", "hmm");
        Delta("text_delta", "text", "One");
        Raw("not json\n{\"broken\n\n[1,2]\nnull\n{\"type\":7}\n{\"type\":\"stream_event\"}");
        Delta("text_delta", "text", " tw\u00f6");
        Delta("text_delta", "text", " \ud83d\ude00");
        Result("success", false, "final \u4f60");
        Line(new { type = "system", subtype = "after" });
    }

    static void Result(string subtype, bool isError, string text) { Line(new { type = "result", subtype = subtype, is_error = isError, result = text }); }
    static void Event(object ev) { Line(new Dictionary<string, object> { { "type", "stream_event" }, { "event", ev } }); }
    static void Delta(string type, string key, string text) { Event(new { type = "content_block_delta", index = 0, delta = new Dictionary<string, object> { { "type", type }, { key, text } } }); }
    static void Line(object message) { Raw(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(message)); }
    static void Raw(string text)
    {
        var bytes = new UTF8Encoding(false).GetBytes(text + "\n");
        using (var stdout = Console.OpenStandardOutput()) stdout.Write(bytes, 0, bytes.Length);
    }
}
