// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using ReactiveGit.Gui.Core.Models.Graph;
using ReactiveGit.Library.Core.Model;

namespace ReactiveGit.Gui.Avalonia.Converters;

/// <summary>Converters that turn git states into the letters and colours the views show.</summary>
public static class GitDisplayConverters
{
    /// <summary>The colour of added files and HEAD.</summary>
    private static readonly ImmutableSolidColorBrush Green = new(Color.FromRgb(0x22, 0xC5, 0x5E));

    /// <summary>The colour of modified files and local branches.</summary>
    private static readonly ImmutableSolidColorBrush Violet = new(Color.FromRgb(0x7C, 0x5C, 0xFF));

    /// <summary>The colour of deleted and conflicted files.</summary>
    private static readonly ImmutableSolidColorBrush Red = new(Color.FromRgb(0xEF, 0x44, 0x44));

    /// <summary>The colour of renamed files and remote branches.</summary>
    private static readonly ImmutableSolidColorBrush Teal = new(Color.FromRgb(0x14, 0xB8, 0xA6));

    /// <summary>The colour of untracked files and tags.</summary>
    private static readonly ImmutableSolidColorBrush Amber = new(Color.FromRgb(0xF5, 0x9E, 0x0B));

    /// <summary>Gets a converter from a working copy file to the letter of its staged change, such as <c>M</c>.</summary>
    public static FuncValueConverter<GitFileStatus?, string> StagedLetter { get; } = new(static file => file is null ? string.Empty : Letter(file.StagedState));

    /// <summary>Gets a converter from a working copy file to the letter of its unstaged change.</summary>
    public static FuncValueConverter<GitFileStatus?, string> UnstagedLetter { get; } =
        new(static file => file is null ? string.Empty : Letter(file.IsConflicted ? GitFileState.Conflicted : file.UnstagedState));

    /// <summary>Gets a converter from a working copy file to the colour of its staged change.</summary>
    public static FuncValueConverter<GitFileStatus?, IBrush?> StagedBrush { get; } = new(static file => file is null ? null : Brush(file.StagedState));

    /// <summary>Gets a converter from a working copy file to the colour of its unstaged change.</summary>
    public static FuncValueConverter<GitFileStatus?, IBrush?> UnstagedBrush { get; } =
        new(static file => file is null ? null : Brush(file.IsConflicted ? GitFileState.Conflicted : file.UnstagedState));

    /// <summary>Gets a converter from a file changed by a commit to its letter.</summary>
    public static FuncValueConverter<GitFileState, string> StateLetter { get; } = new(Letter);

    /// <summary>Gets a converter from a file changed by a commit to its colour.</summary>
    public static FuncValueConverter<GitFileState, IBrush?> StateBrush { get; } = new(Brush);

    /// <summary>Gets a converter from a branch or tag label to its badge colour.</summary>
    public static FuncValueConverter<RefLabelKind, IBrush?> LabelBrush { get; } = new(static kind => kind switch
    {
        RefLabelKind.Head => Green,
        RefLabelKind.RemoteBranch => Teal,
        RefLabelKind.Tag => Amber,
        _ => Violet,
    });

    /// <summary>Gets the letter git uses for a change.</summary>
    /// <param name="state">The change.</param>
    /// <returns>The letter, or an empty string for no change.</returns>
    private static string Letter(GitFileState state) => state switch
    {
        GitFileState.Modified => "M",
        GitFileState.TypeChanged => "T",
        GitFileState.Added => "A",
        GitFileState.Deleted => "D",
        GitFileState.Renamed => "R",
        GitFileState.Copied => "C",
        GitFileState.Conflicted => "U",
        GitFileState.Untracked => "?",
        _ => string.Empty,
    };

    /// <summary>Gets the colour of a change.</summary>
    /// <param name="state">The change.</param>
    /// <returns>The brush.</returns>
    private static ImmutableSolidColorBrush? Brush(GitFileState state) => state switch
    {
        GitFileState.Added => Green,
        GitFileState.Deleted or GitFileState.Conflicted => Red,
        GitFileState.Renamed or GitFileState.Copied => Teal,
        GitFileState.Untracked => Amber,
        GitFileState.Unmodified => null,
        _ => Violet,
    };
}
