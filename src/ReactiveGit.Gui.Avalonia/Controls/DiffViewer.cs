// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;
using AvaloniaEdit.TextMate;
using ReactiveGit.Gui.Core.Models.Diffs;
using TextMateSharp.Grammars;

namespace ReactiveGit.Gui.Avalonia.Controls;

/// <summary>
/// A read-only, virtualised diff view. TextMate's diff grammar colours the lines, the selected hunk gets a band behind
/// it, and the caret line is reported back so the view model can pick the hunk to stage.
/// </summary>
[DebuggerDisplay("{Diff.Lines.Count} lines")]
public sealed class DiffViewer : TextEditor
{
    /// <summary>Defines the <see cref="Diff"/> property.</summary>
    public static readonly StyledProperty<UnifiedDiff> DiffProperty =
        AvaloniaProperty.Register<DiffViewer, UnifiedDiff>(nameof(Diff), UnifiedDiff.Empty);

    /// <summary>Defines the <see cref="SelectedHunk"/> property.</summary>
    public static readonly StyledProperty<int> SelectedHunkProperty =
        AvaloniaProperty.Register<DiffViewer, int>(nameof(SelectedHunk), -1);

    /// <summary>Defines the <see cref="CaretLine"/> property.</summary>
    public static readonly StyledProperty<int> CaretLineProperty =
        AvaloniaProperty.Register<DiffViewer, int>(nameof(CaretLine), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>The grammar and theme registry, shared by every viewer.</summary>
    private static readonly RegistryOptions DarkRegistry = new(ThemeName.DarkPlus);

    /// <summary>The light theme registry.</summary>
    private static readonly RegistryOptions LightRegistry = new(ThemeName.LightPlus);

    /// <summary>The band drawn behind the selected hunk.</summary>
    private readonly HunkBackgroundRenderer _hunkRenderer = new();

    /// <summary>The TextMate colouring attached to this editor.</summary>
    private TextMate.Installation? _textMate;

    /// <summary>Initializes a new instance of the <see cref="DiffViewer"/> class.</summary>
    public DiffViewer()
    {
        IsReadOnly = true;
        ShowLineNumbers = false;
        WordWrap = false;
        FontFamily = new("Cascadia Mono,Consolas,Menlo,DejaVu Sans Mono,monospace");
        Document = new();
        TextArea.TextView.BackgroundRenderers.Add(_hunkRenderer);
        TextArea.Caret.PositionChanged += (_, _) => SetCurrentValue(CaretLineProperty, TextArea.Caret.Line - 1);
    }

    /// <summary>Gets or sets the diff to show.</summary>
    public UnifiedDiff Diff
    {
        get => GetValue(DiffProperty);
        set => SetValue(DiffProperty, value);
    }

    /// <summary>Gets or sets the hunk drawn with a band behind it, or -1 for none.</summary>
    public int SelectedHunk
    {
        get => GetValue(SelectedHunkProperty);
        set => SetValue(SelectedHunkProperty, value);
    }

    /// <summary>Gets or sets the zero-based line the caret is on.</summary>
    public int CaretLine
    {
        get => GetValue(CaretLineProperty);
        set => SetValue(CaretLineProperty, value);
    }

    /// <summary>Gets the style key, so the editor keeps the <see cref="TextEditor"/> template.</summary>
    protected override Type StyleKeyOverride => typeof(TextEditor);

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ApplyTheme();
        ActualThemeVariantChanged += OnThemeVariantChanged;
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ActualThemeVariantChanged -= OnThemeVariantChanged;
        _textMate?.Dispose();
        _textMate = null;
        base.OnDetachedFromVisualTree(e);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);

        if (change.Property == DiffProperty)
        {
            _hunkRenderer.Diff = Diff;
            Document.Text = Diff.Text;
            ScrollToHome();
        }
        else if (change.Property == SelectedHunkProperty)
        {
            _hunkRenderer.Hunk = SelectedHunk;
            TextArea.TextView.InvalidateLayer(KnownLayer.Background);
        }
    }

    /// <summary>Switches the TextMate theme when the app moves between light and dark.</summary>
    /// <param name="sender">The editor.</param>
    /// <param name="e">The event data.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void OnThemeVariantChanged(object? sender, EventArgs e) => ApplyTheme();

    /// <summary>Installs TextMate with the diff grammar and the theme that matches the app.</summary>
    private void ApplyTheme()
    {
        var registry = ActualThemeVariant == ThemeVariant.Light ? LightRegistry : DarkRegistry;
        _textMate?.Dispose();
        _textMate = this.InstallTextMate(registry);
        _textMate.SetGrammar(registry.GetScopeByLanguageId("diff"));
    }

    /// <summary>Draws a band behind the lines of the selected hunk.</summary>
    private sealed class HunkBackgroundRenderer : IBackgroundRenderer
    {
        /// <summary>The band colour: the logo's violet, faint enough to keep the diff colours readable.</summary>
        private static readonly IImmutableSolidColorBrush Band = new ImmutableSolidColorBrush(Color.FromArgb(0x30, 0x7C, 0x5C, 0xFF));

        /// <inheritdoc/>
        public KnownLayer Layer => KnownLayer.Background;

        /// <summary>Gets or sets the diff being shown.</summary>
        public UnifiedDiff Diff { get; set; } = UnifiedDiff.Empty;

        /// <summary>Gets or sets the hunk to draw a band behind, or -1 for none.</summary>
        public int Hunk { get; set; } = -1;

        /// <inheritdoc/>
        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            ArgumentNullException.ThrowIfNull(textView);
            ArgumentNullException.ThrowIfNull(drawingContext);

            if (Hunk < 0 || !textView.VisualLinesValid)
            {
                return;
            }

            foreach (var line in textView.VisualLines)
            {
                var index = line.FirstDocumentLine.LineNumber - 1;
                if (index >= Diff.Lines.Count || Diff.Lines[index].HunkIndex != Hunk)
                {
                    continue;
                }

                drawingContext.FillRectangle(Band, new(0, line.VisualTop - textView.ScrollOffset.Y, textView.Bounds.Width, line.Height));
            }
        }
    }
}
