// Lively tray audio controls, added 2026-12-19 by hyG0611. See LICENSE for GPL v3 terms.
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace Lively.Services
{
    // Hosted by Systray's existing context menu. No new NotifyIcon or background process.
    internal sealed class MusicControls : Control
    {
        readonly ContextMenuStrip menu;
        readonly ToolStripControlHost host;
        readonly Func<int> read;
        readonly Action<int> write;
        readonly Action save;
        readonly string memory;
        int volume, stored, last = 50, dragStart;
        bool dragging, togglePressed, keyboard, switchFocus;
        internal int Volume => volume;
        internal bool IsOn => volume > 0;

        int Px(int n) => (int)Math.Round(n * DeviceDpi / 96d);
        int Mid => Height / 2;
        int LeftStop => Px(17);
        int RightStop => Width - Px(61);

        internal MusicControls(ContextMenuStrip menu, Func<int> read, Action<int> write, Action save, string memory)
        {
            this.menu = menu;
            this.read = read;
            this.write = write;
            this.save = save;
            this.memory = memory;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            AccessibleName = "背景音乐，按空格开关，方向键调节音量";
            AccessibleRole = AccessibleRole.Slider;
            TabStop = true;
            Font = menu.Font;
            Margin = Padding.Empty;
            Cursor = Cursors.Hand;
            host = new ToolStripControlHost(this)
            {
                Name = "WallpaperMusic",
                AutoSize = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                AccessibleName = AccessibleName,
                ControlAlign = ContentAlignment.MiddleCenter
            };
            ResizeHost();
            try
            {
                if (File.Exists(memory) && int.TryParse(File.ReadAllText(memory), out int v) && v > 0 && v <= 100)
                    last = v;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // The current Lively setting still works if the remembered volume is unreadable.
            }

            Sync();
            menu.Items.Add(host);
            menu.Opening += Opening;
            menu.Closed += Closed;
            menu.Closing += Closing;
            DpiChangedAfterParent += (_, _) => ResizeHost();
        }

        void ResizeHost()
        {
            int h = Math.Max(Px(66), 2 * Font.Height + Px(24));
            host.Size = new Size(Math.Max(Px(208), TextRenderer.MeasureText("背景音乐    开   100%", Font).Width + Px(56)), h);
        }

        void Opening(object sender, CancelEventArgs args)
        {
            Sync();
        }

        void Closing(object sender, ToolStripDropDownClosingEventArgs args)
        {
            if (args.CloseReason == ToolStripDropDownCloseReason.ItemClicked && ClientRectangle.Contains(PointToClient(MousePosition)))
                args.Cancel = true;
        }

        void Closed(object sender, ToolStripDropDownClosedEventArgs args)
        {
            EndDrag();
            togglePressed = keyboard = false;
        }

        internal void Sync()
        {
            volume = stored = Math.Clamp(read(), 0, 100);
            if (volume > 0)
                last = volume;
            BackColor = menu.ForeColor.GetBrightness() > .5 ? Color.FromArgb(43, 43, 43) : Color.White;
            ForeColor = menu.ForeColor;
            Invalidate();
        }

        // Preview every movement in memory. A completed drag invokes Commit once.
        void Set(int value)
        {
            value = Math.Clamp(value, 0, 100);
            if (value == volume)
                return;
            volume = value;
            write(volume);
            Invalidate();
            if (IsHandleCreated)
                AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
        }

        void Commit()
        {
            if (stored == volume)
                return;
            if (volume > 0)
                last = volume;
            else if (stored > 0)
                last = stored;
            try
            {
                // Lively stores zero while muted. Keep the previous nonzero level across restarts.
                if (volume == 0)
                {
                    File.WriteAllText(memory + ".tmp", last.ToString());
                    File.Move(memory + ".tmp", memory, true);
                }

                save();
                stored = volume;
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Warn(ex, "Could not persist wallpaper volume");
            }
        }

        internal void Toggle()
        {
            Set(IsOn ? 0 : last);
            Commit();
        }

        void EndDrag()
        {
            if (!dragging)
                return;
            dragging = false;
            if (Capture)
                Capture = false;
            Commit();
        }

        int At(int x) => (int)Math.Round((x - LeftStop) * 100.0 / Math.Max(1, RightStop - LeftStop));

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;
            keyboard = false;
            switchFocus = e.Y < Mid;
            if (switchFocus)
            {
                togglePressed = true;
                return;
            }

            if (e.X > RightStop + Px(12))
                return;
            dragging = true;
            dragStart = volume;
            Capture = true;
            Set(At(e.X));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
                Set(At(e.X));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left)
                return;
            if (togglePressed && e.Y < Mid && ClientRectangle.Contains(e.Location))
                Toggle();
            togglePressed = false;
            EndDrag();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture)
                EndDrag();
        }

        protected override bool IsInputKey(Keys key) => key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(key);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            keyboard = true;
            int step = e.Shift ? 10 : 1;
            switchFocus = e.KeyCode is Keys.Space or Keys.Enter;
            switch (e.KeyCode)
            {
                case Keys.Space:
                case Keys.Enter:
                    Toggle();
                    break;
                case Keys.Left:
                case Keys.Down:
                    Set(volume - step);
                    Commit();
                    break;
                case Keys.Right:
                case Keys.Up:
                    Set(volume + step);
                    Commit();
                    break;
                case Keys.Home:
                    Set(0);
                    Commit();
                    break;
                case Keys.End:
                    Set(100);
                    Commit();
                    break;
                case Keys.Escape when dragging:
                    Set(dragStart);
                    EndDrag();
                    break;
                default:
                    return;
            }

            Invalidate();
            e.SuppressKeyPress = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool dark = BackColor.GetBrightness() < .5;
            var accent = dark ? Color.FromArgb(108, 205, 255) : Color.FromArgb(0, 102, 177);
            var quiet = dark ? Color.FromArgb(184, 184, 184) : Color.FromArgb(97, 97, 97);
            using var off = new SolidBrush(quiet);
            using var active = new SolidBrush(accent);
            using var thumb = new SolidBrush(dark && IsOn ? Color.FromArgb(23, 45, 60) : Color.White);
            int pad = Px(12), right = Width - pad, cy = Mid / 2 + Px(2), r = Px(9);
            const TextFormatFlags fmt = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, "背景音乐", Font, new Rectangle(pad, Px(2), Width / 2, Mid), ForeColor, fmt);
            TextRenderer.DrawText(g, IsOn ? "开" : "关", Font,
                new Rectangle(Width / 2, Px(2), right - 4 * r - Px(7) - Width / 2, Mid),
                IsOn ? ForeColor : quiet, fmt | TextFormatFlags.Right);
            using (var p = new Pen(IsOn ? accent : quiet, 2 * r)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            })
                g.DrawLine(p, right - 3 * r, cy, right - r, cy);
            int knob = IsOn ? right - r : right - 3 * r, inner = r - Px(3);
            g.FillEllipse(thumb, knob - inner, cy - inner, inner * 2, inner * 2);
            int y = Mid + Mid / 2 - Px(2), x = LeftStop + (int)Math.Round((RightStop - LeftStop) * volume / 100d);
            using var track = new Pen(dark ? Color.FromArgb(114, 114, 114) : Color.FromArgb(185, 185, 185), Px(4))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(track, LeftStop, y, RightStop, y);
            if (x > LeftStop)
            {
                track.Color = accent;
                g.DrawLine(track, LeftStop, y, x, y);
            }

            int dot = Px(dragging ? 8 : 7);
            g.FillEllipse(IsOn ? active : off, x - dot, y - dot, dot * 2, dot * 2);
            g.FillEllipse(thumb, x - Px(3), y - Px(3), Px(6), Px(6));
            TextRenderer.DrawText(g, volume + "%", Font,
                new Rectangle(RightStop + Px(8), Mid - Px(2), right - RightStop - Px(8), Mid),
                IsOn ? ForeColor : quiet, fmt | TextFormatFlags.Right);
            if (keyboard && Focused)
                ControlPaint.DrawFocusRectangle(g, new Rectangle(3, (switchFocus ? 0 : Mid) + 1, Width - 6, Mid - 2), ForeColor, BackColor);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && menu != null)
            {
                menu.Opening -= Opening;
                menu.Closing -= Closing;
                menu.Closed -= Closed;
                EndDrag();
            }

            base.Dispose(disposing);
        }
    }
}
