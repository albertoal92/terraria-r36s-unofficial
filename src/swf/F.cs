// inlocuitori goi: pe Linux jocul nu are ferestre Windows.Forms, dar tipurile trebuie sa existe
using System; using System.Drawing;
namespace System.Windows.Forms
{
	public enum FormBorderStyle { None, FixedSingle, Fixed3D, FixedDialog, Sizable, FixedToolWindow, SizableToolWindow }
	public enum FormWindowState { Normal, Minimized, Maximized }
	public interface IMessageFilter { bool PreFilterMessage(ref Message m); }
	public struct Message { public IntPtr HWnd { get; set; } public int Msg { get; set; } public IntPtr WParam { get; set; } public IntPtr LParam { get; set; } public IntPtr Result { get; set; }
		public static Message Create(IntPtr h, int m, IntPtr w, IntPtr l) { return new Message { HWnd = h, Msg = m, WParam = w, LParam = l }; } }
	public static class Application { public static void AddMessageFilter(IMessageFilter f) { } public static void RemoveMessageFilter(IMessageFilter f) { } public static event EventHandler ApplicationExit { add { } remove { } } }
	public static class Clipboard { public static string GetText() { return ""; } public static void SetText(string s) { } }
	public class Control { public Rectangle Bounds { get; set; } public int Width { get; set; } public int Height { get; set; } public Size MinimumSize { get; set; } public void BringToFront() { } public void SendToBack() { } public static Control FromHandle(IntPtr h) { return null; } }
	public class Form : Control { public Point Location { get; set; } public Size ClientSize { get; set; } public FormBorderStyle FormBorderStyle { get; set; } public FormWindowState WindowState { get; set; } public void Activate() { } public static Form ActiveForm { get { return null; } } }
	public class Screen { public Rectangle Bounds { get { return new Rectangle(0, 0, 640, 480); } } public Rectangle WorkingArea { get { return Bounds; } } public string DeviceName { get { return ""; } } public static Screen FromPoint(Point p) { return new Screen(); } public static Screen[] AllScreens { get { return new[] { new Screen() }; } } }
}
