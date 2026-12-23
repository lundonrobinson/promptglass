using System;

static class Tests
{
    static int failed;
    public static void Check(bool ok, string what) { if (!ok) { failed++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        PlacementTests.Run();
        ImproverTests.Run();
        Console.WriteLine(failed == 0 ? "tests ok" : failed + " failed");
        return failed;
    }
}
