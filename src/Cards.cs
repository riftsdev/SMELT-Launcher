using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SmeltLauncher
{
    sealed class Card
    {
        public Game Game;
        public DownloadRecord File;
        public string Id, Title, Subtitle, Cover;
    }

    static class PaintKit
    {
        internal static readonly Color Ink = Color.FromArgb(19, 20, 22), Surface = Color.FromArgb(34, 36, 39),
                                       Accent = Color.FromArgb(255, 121, 46), Soft = Color.FromArgb(188, 189, 194);
        internal static void Art(Graphics g, Rectangle r, Image image, string title, Font initials)
        {
            if (r.Width < 1 || r.Height < 1)
                return;
            if (image != null)
            {
                float scale = Math.Max((float)r.Width / image.Width, (float)r.Height / image.Height);
                var source = new RectangleF((image.Width - r.Width / scale) / 2,
                                            (image.Height - r.Height / scale) / 2, r.Width / scale, r.Height / scale);
                g.DrawImage(image, r, source, GraphicsUnit.Pixel);
            }
            else
            {
                using (var wash = new LinearGradientBrush(r, Color.FromArgb(70, 54, 48), Color.FromArgb(40, 42, 45),
                                                          22f)) g.FillRectangle(wash, r);
                TextRenderer.DrawText(
                    g, (title ?? "S").Substring(0, Math.Min(2, (title ?? "S").Length)).ToUpperInvariant(), initials,
                    r, Color.FromArgb(175, 150, 132),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
        internal static void Text(Graphics g, string s, Font font, Rectangle rect, Color color)
        {
            TextRenderer.DrawText(g, s, font, rect, color,
                                  TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine |
                                      TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                                      TextFormatFlags.NoPrefix);
        }
    }

    sealed class Feature : Control
    {
        readonly CoverCache cache;
        readonly Font heading = new Font("Segoe UI", 25, FontStyle.Bold),
                      small = new Font("Segoe UI", 9, FontStyle.Bold);
        public Card Card;
        public string Summary, Label;
        readonly Timer transition = new Timer { Interval = 30 };
        int fadeFrames;
        public void SelectCard(Card card, string label, string summary)
        {
            Card = card;
            Label = label;
            Summary = summary;
            AccessibleName = card == null ? label : card.Title;
            fadeFrames = cache.Economy ? 0 : 4;
            if (fadeFrames > 0)
                transition.Start();
            Invalidate();
        }
        public Feature(CoverCache cache)
        {
            transition.Tick += (s, e) =>
            {
                if (--fadeFrames <= 0)
                    transition.Stop();
                Invalidate();
            };
            this.cache = cache;
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            AccessibleRole = AccessibleRole.Graphic;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var all = ClientRectangle;
            g.Clear(PaintKit.Surface);
            if (all.Width < 2 || all.Height < 2)
                return;
            int x = (int)(Width * .40);
            PaintKit.Art(g, new Rectangle(x, 0, Width - x, Height), Card == null ? null : cache.Get(Card.Cover),
                         Card == null ? "S" : Card.Title, heading);
            var fade = new Rectangle(x - 1, 0, Math.Max(2, (int)(Width * .27)), Height);
            using (var brush = new LinearGradientBrush(fade, PaintKit.Surface, Color.FromArgb(0, PaintKit.Surface),
                                                       0f)) g.FillRectangle(brush, fade);
            if (fadeFrames > 0 && !cache.Economy)
                using (var shade = new SolidBrush(Color.FromArgb(fadeFrames * 20, PaintKit.Ink)))
                    g.FillRectangle(shade, all);
            int w = (int)(Width * .63) - 24;
            PaintKit.Text(g, Label, small, new Rectangle(22, Height / 5 - 7, w, 24), PaintKit.Accent);
            PaintKit.Text(g, Card == null ? "SMELT" : Card.Title, heading, new Rectangle(19, Height / 5 + 22, w, 58),
                          Color.White);
            PaintKit.Text(g, Summary, Font, new Rectangle(23, Height - 39, w, 27), PaintKit.Soft);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                transition.Dispose();
                heading.Dispose();
                small.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    sealed class CardGrid : ScrollableControl
    {
        readonly CoverCache cache;
        readonly Font heading = new Font("Segoe UI", 11, FontStyle.Bold),
                      initials = new Font("Segoe UI", 26, FontStyle.Bold);
        List<Card> items = new List<Card>();
        public event Action<Card> Chosen;
        int selected = -1;
        const int Row = 168, Gap = 10;
        int Columns
        {
            get {
                return Math.Max(1, ClientSize.Width / 226);
            }
        }
        int CellWidth
        {
            get {
                return Math.Max(1, ClientSize.Width / Columns);
            }
        }
        public CardGrid(CoverCache cache)
        {
            this.cache = cache;
            DoubleBuffered = true;
            AutoScroll = true;
            TabStop = true;
            Dock = DockStyle.Fill;
            SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "Jogos. Use as setas para selecionar.";
        }
        public void Bind(List<Card> cards, string preferred)
        {
            items = cards;
            AutoScrollPosition = Point.Empty;
            LayoutGrid();
            int index = items.FindIndex(i => i.Id == preferred);
            Choose(index < 0 && items.Count > 0 ? 0 : index);
        }
        void LayoutGrid()
        {
            AutoScrollMinSize = new Size(0, ((items.Count + Columns - 1) / Columns) * Row);
            Invalidate();
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (items != null)
                LayoutGrid();
        }
        protected override void OnScroll(ScrollEventArgs e)
        {
            base.OnScroll(e);
            Invalidate();
        }
        void Choose(int i)
        {
            selected = i;
            var card = i < 0 ? null : items[i];
            AccessibleDescription = card == null ? "Nenhum jogo" : card.Title;
            if (Chosen != null)
                Chosen(card);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            int offset = -AutoScrollPosition.Y, cols = Columns, cell = CellWidth;
            int first = offset / Row * cols, end = Math.Min(items.Count, ((offset + Height) / Row + 1) * cols);
            cache.SetViewport(Math.Max(0,end-first));
            for (int i = first; i < end; i++)
            {
                var c = items[i];
                int x = i % cols * cell, y = i / cols * Row - offset, w = cell - Gap;
                var box = new Rectangle(x, y, w, Row - Gap);
                using (var brush = new SolidBrush(PaintKit.Surface)) e.Graphics.FillRectangle(brush, box);
                PaintKit.Art(e.Graphics, new Rectangle(x, y, w, 100),
                             cache.Economy ? null : cache.Get(c.Cover), c.Title, initials);
                PaintKit.Text(e.Graphics, c.Title, heading, new Rectangle(x + 10, y + 103, w - 20, 26), Color.White);
                PaintKit.Text(e.Graphics, c.Subtitle, Font, new Rectangle(x + 10, y + 129, w - 20, 21),
                              PaintKit.Soft);
                if (i == selected)
                    using (var p = new Pen(PaintKit.Accent, 2))
                        e.Graphics.DrawRectangle(p, x + 1, y + 1, w - 3, box.Height - 3);
            }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int column = e.X / CellWidth;
            int i = (e.Y - AutoScrollPosition.Y) / Row * Columns + column;
            if (column < Columns && i >= 0 && i < items.Count)
                Choose(i);
        }
        protected override bool IsInputKey(Keys k)
        {
            return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int delta = e.KeyCode == Keys.Left    ? -1
                        : e.KeyCode == Keys.Right ? 1
                        : e.KeyCode == Keys.Up    ? -Columns
                        : e.KeyCode == Keys.Down  ? Columns
                                                  : 0;
            if (delta == 0 || items.Count == 0)
                return;
            Choose(Math.Max(0, Math.Min(items.Count - 1, selected + delta)));
            int y = selected / Columns * Row, scroll = -AutoScrollPosition.Y;
            if (y < scroll || y + Row > scroll + ClientSize.Height)
                AutoScrollPosition = new Point(0, Math.Max(0, y < scroll ? y : y + Row - ClientSize.Height));
            e.Handled = true;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                heading.Dispose();
                initials.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
