// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveGit.Gui.Core.Models.Graph;

/// <summary>A branch, tag or HEAD label shown next to a commit.</summary>
/// <param name="Text">The label text.</param>
/// <param name="Kind">What the label points at.</param>
[System.Diagnostics.DebuggerDisplay("{Kind} {Text,nq}")]
public sealed record RefLabel(string Text, RefLabelKind Kind)
{
    /// <summary>The prefix git puts before a tag in <c>%D</c> output.</summary>
    private const string TagPrefix = "tag: ";

    /// <summary>The arrow git puts between HEAD and the branch it points at.</summary>
    private const string HeadArrow = "HEAD -> ";

    /// <summary>The name git uses for the checked-out commit.</summary>
    private const string HeadName = "HEAD";

    /// <summary>Turns the decorations git prints with <c>%D</c> into labels.</summary>
    /// <param name="references">The decorations, such as <c>HEAD -&gt; main</c>, <c>origin/main</c> and <c>tag: v1</c>.</param>
    /// <param name="remoteNames">The remote names, used to tell <c>origin/main</c> from a local branch called <c>feature/main</c>.</param>
    /// <returns>The labels, with HEAD first.</returns>
    public static IReadOnlyList<RefLabel> Parse(IReadOnlyList<string> references, ICollection<string> remoteNames)
    {
        ArgumentNullException.ThrowIfNull(references);
        ArgumentNullException.ThrowIfNull(remoteNames);

        if (references.Count == 0)
        {
            return [];
        }

        List<RefLabel> labels = [with(references.Count + 1)];
        foreach (var reference in references)
        {
            if (reference.StartsWith(HeadArrow, StringComparison.Ordinal))
            {
                labels.Insert(0, new(HeadName, RefLabelKind.Head));
                labels.Add(new(reference[HeadArrow.Length..], RefLabelKind.LocalBranch));
            }
            else if (reference == HeadName)
            {
                labels.Insert(0, new(HeadName, RefLabelKind.Head));
            }
            else if (reference.StartsWith(TagPrefix, StringComparison.Ordinal))
            {
                labels.Add(new(reference[TagPrefix.Length..], RefLabelKind.Tag));
            }
            else if (!reference.EndsWith("/HEAD", StringComparison.Ordinal))
            {
                // origin/HEAD only repeats the remote's default branch, which has its own label.
                labels.Add(new(reference, IsRemote(reference, remoteNames) ? RefLabelKind.RemoteBranch : RefLabelKind.LocalBranch));
            }
        }

        return labels;
    }

    /// <summary>Checks whether a decoration names a branch on one of the remotes.</summary>
    /// <param name="reference">The decoration.</param>
    /// <param name="remoteNames">The remote names.</param>
    /// <returns><see langword="true"/> when the decoration starts with a remote name and a slash.</returns>
    private static bool IsRemote(string reference, ICollection<string> remoteNames)
    {
        foreach (var remote in remoteNames)
        {
            if (reference.Length > remote.Length && reference[remote.Length] == '/' && reference.StartsWith(remote, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
