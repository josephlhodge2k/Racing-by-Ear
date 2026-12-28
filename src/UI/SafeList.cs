namespace RacingByEar.UI;

/// <summary>A normal list box that survives being closed while a screen reader is still reading it. Windows Forms walks
/// its accessible items on destruction, and a reader asking for one at that moment makes that walk throw.</summary>
internal sealed class SafeList : ListBox
{
    private const int WmDestroy = 0x0002;
    protected override void WndProc(ref Message m)
    {
        // holding Enter or Escape a little long must not press it again on the next screen
        if (m.Msg == 0x100 && ((long)m.LParam & 0x40000000) != 0 && (int)m.WParam is (0x0D or 0x1B or 0x08)) return;
        if (m.Msg != WmDestroy) { base.WndProc(ref m); return; }
        for (int i = 0; ; i++)
            try { base.WndProc(ref m); return; }
            catch (InvalidOperationException) when (i < 5) { Thread.Sleep(5); }
            catch (InvalidOperationException) { DefWndProc(ref m); return; }
    }
}
