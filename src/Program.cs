using RacingByEar.UI;
namespace RacingByEar;
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--check") { Environment.ExitCode = SelfCheck.Run(args[1]); return; }
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Oops(e.Exception);
        try { Application.Run(new MainForm()); } catch (Exception e) { Oops(e); }
    }
    private static void Oops(Exception e)
    {
        try { Directory.CreateDirectory(Data.Store.Folder); File.AppendAllText(Path.Combine(Data.Store.Folder, "error log.txt"), $"{DateTime.Now}\n{e}\n\n"); } catch { }
        MessageBox.Show("Something went wrong: " + e.Message + "\n\nDetails were saved to error log.txt in Documents, Racing by Ear.", "Racing by Ear");
    }
}
