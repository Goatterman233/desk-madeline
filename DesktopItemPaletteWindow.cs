using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DeskMadeline
{
    /// <summary>
    /// Floating palette of all 35 placeable Celeste desktop level elements. Styled with the
    /// flyout palette so it matches Windows light/dark theme and DWM rounded corners.
    /// </summary>
    internal sealed class DesktopItemPaletteWindow : Form
    {
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2, DWMWA_BORDER_COLOR = 34;
        const int CS_DROPSHADOW = 0x20000, WS_EX_TOOLWINDOW = 0x80;

        /// <summary>Curated palette order matching the macOS port.</summary>
        internal static readonly DesktopItemKind[] Order =
        {
            DesktopItemKind.Heart,
            DesktopItemKind.Bumper,
            DesktopItemKind.Refill,
            DesktopItemKind.DoubleRefill,
            DesktopItemKind.Cloud,
            DesktopItemKind.PinkCloud,
            DesktopItemKind.Spring,
            DesktopItemKind.WallSpringLeft,
            DesktopItemKind.WallSpringRight,
            DesktopItemKind.DreamBlock,
            DesktopItemKind.CrumblePlatform,
            DesktopItemKind.Feather,
            DesktopItemKind.BoosterGreen,
            DesktopItemKind.BoosterRed,
            DesktopItemKind.ZipMover,
            DesktopItemKind.ZipSquare,
            DesktopItemKind.ZipTall,
            DesktopItemKind.SwapBlock,
            DesktopItemKind.MoveBlockLeft,
            DesktopItemKind.MoveBlockRight,
            DesktopItemKind.MoveBlockUp,
            DesktopItemKind.MoveBlockDown,
            DesktopItemKind.KevinBlock,
            DesktopItemKind.DustBunny,
            DesktopItemKind.Puffer,
            DesktopItemKind.Jellyfish,
            DesktopItemKind.Strawberry,
            DesktopItemKind.TouchSwitch,
            DesktopItemKind.SwitchGate,
            DesktopItemKind.CassetteBlue,
            DesktopItemKind.CassettePink,
            DesktopItemKind.CassetteYellow,
            DesktopItemKind.CassetteGreen,
            DesktopItemKind.CoreBlock,
            DesktopItemKind.CoreToggle,
        };

        readonly PetWindow owner;
        readonly FlyoutPalette palette;
        readonly Dictionary<DesktopItemKind, Bitmap> icons = new Dictionary<DesktopItemKind, Bitmap>();
        readonly ToolTip toolTip = new ToolTip { InitialDelay = 450, ReshowDelay = 150, AutoPopDelay = 4000 };
        readonly Panel header;
        readonly Panel scroller;
        readonly Panel grid;
        readonly Label titleLabel;
        readonly Label hintLabel;
        readonly CloseButton closeButton;
        readonly Font titleFont;
        readonly Font hintFont;

        bool draggingHeader;
        Point headerDragOrigin;
        Point headerWindowOrigin;

        public DesktopItemPaletteWindow(PetWindow owner, Func<DesktopItemKind, Bitmap> iconFactory, Point? anchor = null)
        {
            this.owner = owner;
            palette = FlyoutPalette.Current();

            Text = Loc.T("Flyout.DesktopItems");
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            Font = SystemFonts.MessageBoxFont;
            BackColor = palette.Back;
            ForeColor = palette.Text;
            TopMost = owner.AlwaysOnTop;

            int em = Font.Height;
            int tileW = Math.Max(158, em * 10);
            int tileH = Math.Max(44, em * 2 + 12);
            int gap = 8;
            int pad = 12;
            int scrollReserve = SystemInformation.VerticalScrollBarWidth + 4;
            int contentW = pad * 2 + tileW * 2 + gap + scrollReserve;

            Screen screen = Screen.FromPoint(anchor ?? Cursor.Position);
            Rectangle area = screen.WorkingArea;
            int headerH = em * 2 + 22;
            int maxH = Math.Min(520, Math.Max(260, area.Height - 40));

            Size = new Size(contentW, maxH);
            PlaceNear(anchor ?? Cursor.Position, area);

            header = new Panel
            {
                Dock = DockStyle.Top,
                Height = headerH,
                BackColor = palette.Back,
                Padding = new Padding(pad, 10, pad, 6),
            };
            header.MouseDown += HeaderMouseDown;
            header.MouseMove += HeaderMouseMove;
            header.MouseUp += HeaderMouseUp;
            header.Paint += (_, e) =>
            {
                using var pen = new Pen(palette.Border);
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            closeButton = new CloseButton(palette)
            {
                Size = new Size(28, 28),
                Location = new Point(contentW - 28 - 8, 8),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            closeButton.Click += (_, _) => Close();
            toolTip.SetToolTip(closeButton, Loc.T("Common.Close"));

            titleFont = new Font(Font, FontStyle.Bold);
            titleLabel = new Label
            {
                Text = Loc.T("Flyout.DesktopItems"),
                Font = titleFont,
                ForeColor = palette.Text,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(pad, 8),
            };
            titleLabel.MouseDown += HeaderMouseDown;
            titleLabel.MouseMove += HeaderMouseMove;
            titleLabel.MouseUp += HeaderMouseUp;

            hintFont = new Font(Font.FontFamily, Math.Max(7.5f, Font.Size - 1f));
            hintLabel = new Label
            {
                Text = Loc.T("Palette.Hint"),
                Font = hintFont,
                ForeColor = palette.Secondary,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(pad, 8 + em + 2),
            };
            hintLabel.MouseDown += HeaderMouseDown;
            hintLabel.MouseMove += HeaderMouseMove;
            hintLabel.MouseUp += HeaderMouseUp;

            header.Controls.Add(closeButton);
            header.Controls.Add(titleLabel);
            header.Controls.Add(hintLabel);

            scroller = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = palette.Back,
                Padding = new Padding(0, 6, 0, 8),
            };

            int rows = (Order.Length + 1) / 2;
            int gridH = rows * (tileH + gap) + pad;
            grid = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(contentW - scrollReserve, gridH),
                BackColor = palette.Back,
            };

            for (int i = 0; i < Order.Length; i++)
            {
                DesktopItemKind kind = Order[i];
                Bitmap icon = iconFactory?.Invoke(kind);
                if (icon != null) icons[kind] = icon;

                string label = ItemTitle(kind);
                int col = i % 2;
                int row = i / 2;
                var tile = new ItemTile(this, palette, kind, label, icon)
                {
                    Location = new Point(pad + col * (tileW + gap), 6 + row * (tileH + gap)),
                    Size = new Size(tileW, tileH),
                };
                toolTip.SetToolTip(tile, label);
                grid.Controls.Add(tile);
            }

            scroller.Controls.Add(grid);
            Controls.Add(scroller);
            Controls.Add(header);
        }

        internal static string ItemTitle(DesktopItemKind kind) => Loc.T("Item." + kind);

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= CS_DROPSHADOW;
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = DWMWCP_ROUND;
            DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
            int border = palette.Border.R | (palette.Border.G << 8) | (palette.Border.B << 16);
            DwmSetWindowAttribute(Handle, DWMWA_BORDER_COLOR, ref border, sizeof(int));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                owner.ClearPalettePreview();
                Close();
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            owner.ClearPalettePreview();
            foreach (Bitmap bmp in icons.Values) bmp.Dispose();
            icons.Clear();
            titleFont.Dispose();
            hintFont.Dispose();
            toolTip.Dispose();
            base.OnFormClosed(e);
        }

        void PlaceNear(Point anchor, Rectangle area)
        {
            int x = anchor.X + 16;
            if (x + Width > area.Right - 8) x = anchor.X - Width - 16;
            x = Math.Max(area.Left + 8, Math.Min(x, area.Right - Width - 8));
            int y = Math.Max(area.Top + 8, Math.Min(anchor.Y - 32, area.Bottom - Height - 8));
            Location = new Point(x, y);
        }

        void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            draggingHeader = true;
            headerDragOrigin = Cursor.Position;
            headerWindowOrigin = Location;
            if (sender is Control c) c.Capture = true;
        }

        void HeaderMouseMove(object sender, MouseEventArgs e)
        {
            if (!draggingHeader || (e.Button & MouseButtons.Left) == 0) return;
            Point now = Cursor.Position;
            Location = new Point(
                headerWindowOrigin.X + now.X - headerDragOrigin.X,
                headerWindowOrigin.Y + now.Y - headerDragOrigin.Y);
        }

        void HeaderMouseUp(object sender, MouseEventArgs e)
        {
            if (!draggingHeader) return;
            draggingHeader = false;
            if (sender is Control c) c.Capture = false;
        }

        internal void OnTileDragMove(DesktopItemKind kind, Bitmap icon, Point screenPoint)
            => owner.UpdatePalettePreview(kind, icon, screenPoint);

        internal void OnTileDragEnd(DesktopItemKind kind, Point screenPoint, bool cancel)
        {
            owner.ClearPalettePreview();
            if (cancel || Bounds.Contains(screenPoint)) return;
            if (!CanDropAt(screenPoint)) return;
            owner.PlaceDesktopItem(kind, screenPoint);
        }

        static bool CanDropAt(Point point)
        {
            foreach (Screen screen in Screen.AllScreens)
                if (screen.WorkingArea.Contains(point)) return true;
            return false;
        }

        sealed class ItemTile : Control
        {
            readonly DesktopItemPaletteWindow host;
            readonly FlyoutPalette palette;
            readonly DesktopItemKind kind;
            readonly string title;
            readonly Bitmap icon;
            bool hovered;
            bool pointerDown;
            bool dragging;
            Point downScreen;

            public ItemTile(DesktopItemPaletteWindow host, FlyoutPalette palette,
                DesktopItemKind kind, string title, Bitmap icon)
            {
                this.host = host;
                this.palette = palette;
                this.kind = kind;
                this.title = title;
                this.icon = icon;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = palette.Back;
                Cursor = icon != null ? Cursors.Hand : Cursors.Default;
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left || icon == null) return;
                pointerDown = true;
                dragging = false;
                downScreen = Cursor.Position;
                Capture = true;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (!pointerDown || (e.Button & MouseButtons.Left) == 0 || icon == null) return;
                Point now = Cursor.Position;
                if (!dragging)
                {
                    int dx = now.X - downScreen.X, dy = now.Y - downScreen.Y;
                    if (dx * dx + dy * dy < 16) return;
                    dragging = true;
                }
                host.OnTileDragMove(kind, icon, now);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (e.Button != MouseButtons.Left || !pointerDown) return;
                bool wasDragging = dragging;
                pointerDown = false;
                dragging = false;
                Capture = false;
                if (wasDragging) host.OnTileDragEnd(kind, Cursor.Position, cancel: false);
            }

            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                base.OnMouseCaptureChanged(e);
                if (pointerDown && !Capture)
                {
                    bool wasDragging = dragging;
                    pointerDown = false;
                    dragging = false;
                    if (wasDragging) host.OnTileDragEnd(kind, Cursor.Position, cancel: true);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                Color fill = hovered && icon != null ? palette.Hover : palette.Control;
                Color border = hovered && icon != null ? palette.Accent : palette.ControlBorder;

                using (GraphicsPath path = RoundedPath(rect, 8f))
                using (var brush = new SolidBrush(fill))
                using (var pen = new Pen(border, 1f))
                {
                    g.FillPath(brush, path);
                    g.DrawPath(pen, path);
                }

                if (icon != null)
                {
                    float scale = Math.Min(2f, Math.Min(38f / icon.Width, (Height - 10f) / icon.Height));
                    int iw = Math.Max(1, (int)Math.Round(icon.Width * scale));
                    int ih = Math.Max(1, (int)Math.Round(icon.Height * scale));
                    int ix = 26 - iw / 2;
                    int iy = (Height - ih) / 2;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(icon, new Rectangle(ix, iy, iw, ih));
                }

                var textRect = new Rectangle(50, 0, Math.Max(1, Width - 56), Height);
                Color ink = icon != null ? palette.Text : palette.Secondary;
                TextRenderer.DrawText(g, title, Font, textRect, ink,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        sealed class CloseButton : Control
        {
            readonly FlyoutPalette palette;
            bool hovered;

            public CloseButton(FlyoutPalette palette)
            {
                this.palette = palette;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.UserPaint, true);
                BackColor = palette.Back;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (hovered)
                {
                    using GraphicsPath path = RoundedPath(new RectangleF(1, 1, Width - 2, Height - 2), 6f);
                    using var fill = new SolidBrush(palette.Hover);
                    g.FillPath(fill, path);
                }
                int pad = 9;
                using var pen = new Pen(hovered ? palette.Text : palette.Secondary, 1.5f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                };
                g.DrawLine(pen, pad, pad, Width - pad, Height - pad);
                g.DrawLine(pen, Width - pad, pad, pad, Height - pad);
            }
        }

        static GraphicsPath RoundedPath(RectangleF r, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
