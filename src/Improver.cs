using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Runs Claude Code once to rewrite a prompt.
static class Improver
{
    public static TimeSpan Limit = TimeSpan.FromMinutes(3); // only the tests change it

    // Full path of claude.exe, or null when it is not installed.
    public static string Find()
    {
        var folders = Environment.ExpandEnvironmentVariables(@"%USERPROFILE%\.local\bin;%PATH%").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        // An npm install has only claude.cmd.
        return folders.SelectMany(f => new[] { ".exe", ".cmd" }, (f, ext) => f.Trim(' ', '"').TrimEnd('\\') + @"\claude" + ext).FirstOrDefault(File.Exists);
    }

    // onText gets the whole text so far, on a worker thread. The task ends with the final text.
    // Fails with an Exception whose Message can be shown to the user as it is; cancelling kills the process and throws OperationCanceledException.
    public static Task<string> Run(string claudeExe, string prompt, Action<string> onText, CancellationToken cancel)
    {
        return Task.Run(() => RunNow(claudeExe, prompt, onText, cancel), cancel);
    }

    static string RunNow(string claudeExe, string prompt, Action<string> onText, CancellationToken cancel)
    {
        string folder = Environment.ExpandEnvironmentVariables(@"%LOCALAPPDATA%\PromptGlass"), instructions = folder + @"\improve.md";
        WriteInstructions(folder, instructions);
        var info = new ProcessStartInfo(claudeExe, "-p --safe-mode --tools \"\" --no-session-persistence --system-prompt-file \"" + instructions + "\" --output-format stream-json --include-partial-messages --verbose")
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        // The default of 10 keeps the user waiting for minutes when there is no internet.
        info.EnvironmentVariables["CLAUDE_CODE_MAX_RETRIES"] = "3";

        var text = new StringBuilder();
        object result = null;
        string errors;
        using (var job = new Job())
        using (var claude = Process.Start(info))
        using (var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel))
        {
            job.Add(claude);
            stop.CancelAfter(Limit);
            using (stop.Token.Register(job.Kill))
            {
                var stderr = claude.StandardError.ReadToEndAsync();
                var input = new UTF8Encoding(false).GetBytes("<prompt_to_improve>\n" + prompt + "\n</prompt_to_improve>");
                // Fails unseen when claude quits early; its output then says why.
                Task.Run(() => { using (var stdin = claude.StandardInput.BaseStream) stdin.Write(input, 0, input.Length); });

                var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                string line;
                while ((line = claude.StandardOutput.ReadLine()) != null)
                {
                    if (result == null) stop.CancelAfter(Limit); // a long answer may take its time as long as it keeps coming
                    object message;
                    try { message = json.DeserializeObject(line); }
                    catch (Exception) { continue; }

                    string type = Get(message, "type") as string;
                    object ev = Get(message, "event"), delta = Get(ev, "delta");
                    if (type == "result")
                    {
                        result = message;
                        stop.CancelAfter(3000); // the answer is in, do not wait long for the exit
                    }
                    else if (type == "stream_event" && Get(ev, "type") as string == "message_start") text.Clear(); // also sent when a broken answer is retried
                    else if (type == "stream_event" && Get(ev, "type") as string == "content_block_delta" && Get(delta, "type") as string == "text_delta")
                        onText(text.Append(Get(delta, "text")).ToString());
                }
                errors = stderr.Result;
            }
            if (result == null) cancel.ThrowIfCancellationRequested();
            if (result == null && stop.IsCancellationRequested) throw new Exception("Claude took too long to answer. Please try again.");
        }

        string answer = (Get(result, "result") as string ?? "").Trim();
        if (Get(result, "subtype") as string != "success" || true.Equals(Get(result, "is_error")))
        {
            var list = Get(result, "errors") as IEnumerable;
            throw new Exception(Explain(answer != "" ? answer : list != null ? string.Join("\n", list.Cast<object>()) : errors));
        }
        if (answer == "") answer = text.ToString().Trim();
        if (answer == "") throw new Exception("Claude gave an empty answer. Please try again.");
        return answer;
    }

    static void WriteInstructions(string folder, string file)
    {
        using (var resource = typeof(Improver).Assembly.GetManifestResourceStream("improve.md"))
        using (var bytes = new MemoryStream())
        {
            resource.CopyTo(bytes);
            Directory.CreateDirectory(folder);
            if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(bytes.ToArray())) File.WriteAllBytes(file, bytes.ToArray());
        }
    }

    static object Get(object o, string key)
    {
        var d = o as IDictionary<string, object>;
        object value;
        return d != null && d.TryGetValue(key, out value) ? value : null;
    }

    // Wordings: https://code.claude.com/docs/en/errors
    static string Explain(string error)
    {
        if (error.IndexOf("another Claude Code process", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Claude Code is busy signing in again. Try again in a minute.";
        if (Regex.IsMatch(error, "logged in|login|sign in again|failed to authenticate|invalid authentication", RegexOptions.IgnoreCase))
            return "Claude Code is not signed in. Run claude in a terminal and sign in.";
        if (Regex.IsMatch(error, "unable to connect|can.t reach the api|no internet|connection (refused|dropped|error)|request timed out|ENOTFOUND|ECONN", RegexOptions.IgnoreCase))
            return "Claude could not be reached. Check your internet connection.";
        // A reached usage limit is already one plain sentence: "You've hit your session limit · resets 3:45pm".
        var lines = error.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList();
        string first = lines.FirstOrDefault(l => l.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0) ?? lines.FirstOrDefault() ?? "Claude Code stopped without an answer. Please try again.";
        return first.Length > 200 ? first.Substring(0, 200) + "..." : first;
    }

    // Windows ends every process in the job when it is killed or its handle closes, so also when this app dies.
    sealed class Job : IDisposable
    {
        readonly IntPtr handle = CreateJobObject(IntPtr.Zero, null);

        public Job()
        {
            var limits = new byte[144]; // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, 64-bit
            limits[17] = 0x20; // LimitFlags at offset 16 = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE (0x2000)
            if (!SetInformationJobObject(handle, 9, limits, limits.Length)) throw new Win32Exception();
        }

        public void Add(Process p)
        {
            if (AssignProcessToJobObject(handle, p.Handle) || p.HasExited) return;
            p.Kill();
            throw new Exception("Windows could not start Claude Code safely. Please try again.");
        }

        public void Kill() { TerminateJobObject(handle, 1); }
        public void Dispose() { CloseHandle(handle); }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr security, string name);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int kind, byte[] info, int size);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job, uint exitCode);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    }
}
