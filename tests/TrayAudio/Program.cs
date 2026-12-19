using Lively.Services;
using System.Reflection;

namespace TrayAudio.Tests;

// Run on an STA thread so WinForms can create controls without launching Lively.
internal static class Program
{
    private const BindingFlags InstanceMember = BindingFlags.Instance | BindingFlags.NonPublic;

    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();

        var temp = Directory.CreateTempSubdirectory("TrayAudio-");
        string memory = Path.Combine(temp.FullName, "volume.txt");
        int volume = 80;
        int saves = 0;

        MusicControls Create(ContextMenuStrip menu) =>
            new(menu, () => volume, value => volume = value, () => saves++, memory);

        try
        {
            using var menu = new ContextMenuStrip { ForeColor = Color.AliceBlue };
            using var control = Create(menu);
            menu.PerformLayout();
            _ = menu.Handle;
            _ = control.Handle;
            Require(menu.Items.Count == 1 && menu.Items[0] is ToolStripControlHost host
                && host.Control == control, "Audio controls were not added to the supplied menu.");
            Require(control.Volume == 80 && saves == 0, "Opening must only read the current volume.");

            // Exercise the control's own WinForms event handlers without moving the system cursor.
            int left = SliderStop(control, "LeftStop");
            int right = SliderStop(control, "RightStop");
            int y = control.Height * 3 / 4;
            int middle = (left + right) / 2;
            Mouse(control, "OnMouseDown", right, y);
            Mouse(control, "OnMouseMove", middle, y);
            Require(Math.Abs(volume - 50) <= 1 && saves == 0, "A drag should preview without saving.");
            Mouse(control, "OnMouseUp", middle, y);
            Require(saves == 1, "Releasing a drag should save exactly once.");
            int remembered = volume;

            Click(control, control.Width / 2, control.Height / 4);
            Require(!control.IsOn && volume == 0, "Clicking the toggle should mute.");
            using (var reopened = new ContextMenuStrip())
            using (var next = Create(reopened))
            {
                Require(!next.IsOn, "A recreated control should respect mute.");
                next.Toggle();
                Require(volume == remembered, "Unmuting must restore the last nonzero value.");
            }

            control.Sync();
            Click(control, left, y);
            Require(volume == 0, "The left endpoint should mute.");
            Click(control, right, y);
            Require(volume == 100, "The right endpoint should set full wallpaper volume.");

            int previousSaves = saves;
            volume = 37; // A change made in Lively Settings between menu openings.
            control.Sync();
            Require(control.Volume == 37 && saves == previousSaves, "External volume did not sync.");
            control.Toggle();
            control.Toggle();
            Require(volume == 37, "The external value was not remembered.");

            foreach (var color in new[] { Color.AliceBlue, Color.Black })
            {
                menu.ForeColor = color;
                control.Sync();
                using var bitmap = new Bitmap(control.Width, control.Height);
                control.DrawToBitmap(bitmap, control.ClientRectangle);
                Require(control.ForeColor == color, "The control did not follow the menu theme.");
            }
            Console.WriteLine("PASS  Tray integration, drag, mute, restore, limits, settings sync and theme rendering");
        }
        finally
        {
            File.Delete(memory);
            File.Delete(memory + ".tmp");
            temp.Delete();
        }
    }

    private static int SliderStop(MusicControls control, string name) =>
        (int)typeof(MusicControls).GetProperty(name, InstanceMember).GetValue(control);

    private static void Mouse(MusicControls control, string method, int x, int y)
    {
        var args = new MouseEventArgs(MouseButtons.Left, 1, x, y, 0);
        typeof(MusicControls).GetMethod(method, InstanceMember).Invoke(control, new object[] { args });
    }

    private static void Click(MusicControls control, int x, int y)
    {
        Mouse(control, "OnMouseDown", x, y);
        Mouse(control, "OnMouseUp", x, y);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
