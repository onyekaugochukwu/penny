using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Threading;

namespace Penny
{
    /// <summary>Fading ink: marks wait a moment, fade out, then disappear.</summary>
    public sealed class InkFader
    {
        private sealed class Item
        {
            public InkCanvas Canvas;
            public Stroke Stroke;
            public UIElement Element;
            public byte BaseAlpha;
            public double BornAt;
            public bool WasHighlighter;  // WPF draws highlighters at fixed opacity, so they fade as normal ink
            public bool Fading;
        }

        private readonly List<Item> _items = new();
        private readonly DispatcherTimer _timer;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly UndoManager _undo;
        private readonly Func<double> _delay;
        private readonly Func<double> _duration;

        public InkFader(UndoManager undo, Func<double> delaySeconds, Func<double> durationSeconds)
        {
            _undo = undo;
            _delay = delaySeconds;
            _duration = durationSeconds;
            _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            _timer.Tick += (s, e) => Tick();
        }

        private double Now => _clock.Elapsed.TotalSeconds;

        public void Track(InkCanvas canvas, Stroke stroke)
        {
            _items.Add(new Item { Canvas = canvas, Stroke = stroke, BaseAlpha = stroke.DrawingAttributes.Color.A, BornAt = Now });
            if (!_timer.IsEnabled) _timer.Start();
        }

        public void Track(InkCanvas canvas, UIElement element)
        {
            _items.Add(new Item { Canvas = canvas, Element = element, BornAt = Now });
            if (!_timer.IsEnabled) _timer.Start();
        }

        /// <summary>Stop fading everything (fading switched off): restore full opacity.</summary>
        public void ReleaseAll()
        {
            foreach (var it in _items) Restore(it);
            _items.Clear();
            _timer.Stop();
        }

        private static void Restore(Item it)
        {
            if (it.Stroke != null)
            {
                var da = it.Stroke.DrawingAttributes;
                var c = da.Color;
                if (c.A != it.BaseAlpha) da.Color = Color.FromArgb(it.BaseAlpha, c.R, c.G, c.B);
                if (it.WasHighlighter && !da.IsHighlighter) da.IsHighlighter = true;
            }
            if (it.Element != null) it.Element.Opacity = 1;
            it.Fading = false;
        }

        /// <summary>Forget items whose canvas was cleared.</summary>
        public void Reset()
        {
            _items.Clear();
            _timer.Stop();
        }

        private void Tick()
        {
            double now = Now, delay = _delay(), dur = Math.Max(0.05, _duration());
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var it = _items[i];
                // Already gone (erased / undone)?
                bool alive = it.Stroke != null ? it.Canvas.Strokes.Contains(it.Stroke) : it.Canvas.Children.Contains(it.Element);
                if (!alive)
                {
                    // It may come back via undo; in that case it should not stay faded.
                    Restore(it);
                    _items.RemoveAt(i);
                    continue;
                }

                double t = (now - it.BornAt - delay) / dur;
                if (t <= 0) continue;
                if (t >= 1)
                {
                    _undo.Silently(() =>
                    {
                        if (it.Stroke != null) it.Canvas.Strokes.Remove(it.Stroke);
                        else it.Canvas.Children.Remove(it.Element);
                    });
                    if (it.Stroke != null) _undo.Forget(it.Stroke); else _undo.Forget(it.Element);
                    _items.RemoveAt(i);
                    continue;
                }

                // Ease-in so the mark lingers, then slips away.
                double k = 1 - t * t;
                if (it.Stroke != null)
                {
                    var da = it.Stroke.DrawingAttributes;
                    if (!it.Fading)
                    {
                        it.Fading = true;
                        if (da.IsHighlighter)
                        {
                            it.WasHighlighter = true;
                            da.IsHighlighter = false;
                        }
                    }
                    double start = it.WasHighlighter ? it.BaseAlpha * 0.5 : it.BaseAlpha;
                    var c = da.Color;
                    byte a = (byte)Math.Round(start * k);
                    if (a != c.A) da.Color = Color.FromArgb(a, c.R, c.G, c.B);
                }
                else
                {
                    it.Element.Opacity = k;
                }
            }
            if (_items.Count == 0) _timer.Stop();
        }
    }
}
