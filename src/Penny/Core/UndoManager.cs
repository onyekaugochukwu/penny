using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;

namespace Penny
{
    /// <summary>One canvas' share of an undoable step.</summary>
    internal sealed class CanvasChange
    {
        public InkCanvas Canvas;
        public readonly List<Stroke> AddedStrokes = new();
        public readonly List<Stroke> RemovedStrokes = new();
        public readonly List<UIElement> AddedElements = new();
        public readonly List<UIElement> RemovedElements = new();

        public bool IsEmpty => AddedStrokes.Count == 0 && RemovedStrokes.Count == 0 &&
                               AddedElements.Count == 0 && RemovedElements.Count == 0;

        public void AddStroke(Stroke s)
        {
            if (!RemovedStrokes.Remove(s)) AddedStrokes.Add(s);
        }

        public void RemoveStroke(Stroke s)
        {
            if (!AddedStrokes.Remove(s)) RemovedStrokes.Add(s);
        }

        public void AddElement(UIElement e)
        {
            if (!RemovedElements.Remove(e)) AddedElements.Add(e);
        }

        public void RemoveElement(UIElement e)
        {
            if (!AddedElements.Remove(e)) RemovedElements.Add(e);
        }
    }

    internal sealed class UndoStep
    {
        public readonly List<CanvasChange> Changes = new();

        public CanvasChange For(InkCanvas c)
        {
            var ch = Changes.FirstOrDefault(x => x.Canvas == c);
            if (ch == null) { ch = new CanvasChange { Canvas = c }; Changes.Add(ch); }
            return ch;
        }

        public bool IsEmpty => Changes.All(c => c.IsEmpty);
    }

    /// <summary>
    /// Global undo/redo across every screen's canvas. Changes made between BeginGroup/EndGroup
    /// (e.g. one eraser drag, or "clear all") become a single step.
    /// </summary>
    public sealed class UndoManager
    {
        private const int MaxSteps = 300;
        private readonly LinkedList<UndoStep> _undo = new();
        private readonly Stack<UndoStep> _redo = new();
        private UndoStep _group;
        private int _groupDepth;

        /// <summary>True while undo/redo (or other internal code) is changing canvases; canvases must not record.</summary>
        public bool IsApplying { get; private set; }

        public event Action Changed;

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        public void BeginGroup()
        {
            if (_groupDepth++ == 0) _group = new UndoStep();
        }

        public void EndGroup()
        {
            if (_groupDepth == 0) return;
            if (--_groupDepth == 0)
            {
                var g = _group;
                _group = null;
                if (g != null && !g.IsEmpty) Push(g);
            }
        }

        public void RecordStrokes(InkCanvas canvas, IEnumerable<Stroke> added, IEnumerable<Stroke> removed)
        {
            if (IsApplying) return;
            Record(step =>
            {
                var ch = step.For(canvas);
                if (removed != null) foreach (var s in removed) ch.RemoveStroke(s);
                if (added != null) foreach (var s in added) ch.AddStroke(s);
            });
        }

        public void RecordElements(InkCanvas canvas, IEnumerable<UIElement> added, IEnumerable<UIElement> removed)
        {
            if (IsApplying) return;
            Record(step =>
            {
                var ch = step.For(canvas);
                if (removed != null) foreach (var e in removed) ch.RemoveElement(e);
                if (added != null) foreach (var e in added) ch.AddElement(e);
            });
        }

        private void Record(Action<UndoStep> fill)
        {
            if (_group != null) { fill(_group); return; }
            var step = new UndoStep();
            fill(step);
            if (!step.IsEmpty) Push(step);
        }

        private void Push(UndoStep step)
        {
            _undo.AddLast(step);
            while (_undo.Count > MaxSteps) _undo.RemoveFirst();
            _redo.Clear();
            Changed?.Invoke();
        }

        public void Undo()
        {
            if (_undo.Count == 0) return;
            var step = _undo.Last.Value;
            _undo.RemoveLast();
            Apply(step, reverse: true);
            _redo.Push(step);
            Changed?.Invoke();
        }

        public void Redo()
        {
            if (_redo.Count == 0) return;
            var step = _redo.Pop();
            Apply(step, reverse: false);
            _undo.AddLast(step);
            Changed?.Invoke();
        }

        /// <summary>Run an action that changes canvases without it being recorded.</summary>
        public void Silently(Action a)
        {
            bool was = IsApplying;
            IsApplying = true;
            try { a(); }
            finally { IsApplying = was; }
        }

        private void Apply(UndoStep step, bool reverse)
        {
            Silently(() =>
            {
                foreach (var ch in step.Changes)
                {
                    var strokes = ch.Canvas.Strokes;
                    var toRemove = reverse ? ch.AddedStrokes : ch.RemovedStrokes;
                    var toAdd = reverse ? ch.RemovedStrokes : ch.AddedStrokes;
                    foreach (var s in toRemove) if (strokes.Contains(s)) strokes.Remove(s);
                    foreach (var s in toAdd) if (!strokes.Contains(s)) strokes.Add(s);

                    var kids = ch.Canvas.Children;
                    var elRemove = reverse ? ch.AddedElements : ch.RemovedElements;
                    var elAdd = reverse ? ch.RemovedElements : ch.AddedElements;
                    foreach (var e in elRemove) if (kids.Contains(e)) kids.Remove(e);
                    foreach (var e in elAdd)
                    {
                        if (!kids.Contains(e))
                        {
                            e.Visibility = Visibility.Visible;
                            kids.Add(e);
                        }
                    }
                }
            });
        }

        /// <summary>Drop a stroke from history (used when fading ink removes it for good).</summary>
        public void Forget(Stroke s)
        {
            foreach (var step in _undo.Concat(_redo))
                foreach (var ch in step.Changes) { ch.AddedStrokes.Remove(s); ch.RemovedStrokes.Remove(s); }
            Prune();
        }

        public void Forget(UIElement e)
        {
            foreach (var step in _undo.Concat(_redo))
                foreach (var ch in step.Changes) { ch.AddedElements.Remove(e); ch.RemovedElements.Remove(e); }
            Prune();
        }

        /// <summary>Drop everything that involves a canvas that no longer exists (monitor unplugged).</summary>
        public void ForgetCanvas(InkCanvas c)
        {
            foreach (var step in _undo.Concat(_redo)) step.Changes.RemoveAll(ch => ch.Canvas == c);
            Prune();
        }

        private void Prune()
        {
            var node = _undo.First;
            while (node != null)
            {
                var next = node.Next;
                if (node.Value.IsEmpty) _undo.Remove(node);
                node = next;
            }
            if (_redo.Any(s => s.IsEmpty))
            {
                var keep = _redo.Reverse().Where(s => !s.IsEmpty).ToList();
                _redo.Clear();
                foreach (var s in keep) _redo.Push(s);
            }
            Changed?.Invoke();
        }

        public void ClearHistory()
        {
            _undo.Clear();
            _redo.Clear();
            Changed?.Invoke();
        }
    }
}
