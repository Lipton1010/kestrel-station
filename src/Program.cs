namespace Kestrel;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args is ["--check-legacy-saves", var fixtures, var legacyReceipt])
            return LegacySaveCheck.Run(fixtures, legacyReceipt);
        if (args is ["--check-tutor-lifecycle", var lifecycleReceipt])
            return FieldDeskCheck.Lifecycle(lifecycleReceipt).GetAwaiter().GetResult();
        if (args is ["--compare-tutor", var comparison])
        {
            try { return FieldDeskCheck.Compare(comparison).GetAwaiter().GetResult(); }
            finally { LocalTutor.Shutdown(); }
        }
        if (args is ["--check-field-desk", var destination])
        {
            try { return FieldDeskCheck.Run(destination).GetAwaiter().GetResult(); }
            finally { LocalTutor.Shutdown(); }
        }
        if (args is ["--export-field-check", var probeFile])
            return FieldDeskCheck.Run(probeFile, export: true).GetAwaiter().GetResult();
        if (args is ["--export-field-holdout", var examples, var prompts])
            return FieldDeskCheck.ExportHoldout(examples, prompts);
        if (args is ["--self-test", var receipt])
        {
            try
            {
                Environment.SetEnvironmentVariable("KESTREL_SAVE_DIR", Path.Combine(Path.GetDirectoryName(Path.GetFullPath(receipt))!, "self-test-" + Guid.NewGuid().ToString("N")));
                Acceptance.RunAsync().GetAwaiter().GetResult();
                File.WriteAllText(receipt, "PASS: relay contracts, dual-state grading, streaks, both playable unlock paths, Medium, error highlighting and replay; bundled Python I/O, errors and interruption; radio opening, deduction, branches and save compatibility; director gating, tiering and cancellation; records-room checker, shutdown investigation, four authored mystery scenarios, and field desk source validation.");
                return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(receipt, ex.ToString());
                return 1;
            }
        }

        if (args.Length > 0 && args[0].StartsWith("--", StringComparison.Ordinal))
            return 2;

        // Test seam: an isolated save directory gets its own single-instance scope so parallel test sessions can run.
        string? saveScope = Environment.GetEnvironmentVariable("KESTREL_SAVE_DIR");
        string deskName = string.IsNullOrEmpty(saveScope) ? "KestrelStationRadioDesk"
            : "KestrelStationRadioDesk-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(saveScope).ToUpperInvariant())))[..16];
        using var singleDesk = new Mutex(true, @"Local\" + deskName, out bool first);
        if (!first) return 0;
        ApplicationConfiguration.Initialize();
        try { Application.Run(new RadioDesk()); }
        finally { LocalTutor.Shutdown(); }
        return 0;
    }
}



