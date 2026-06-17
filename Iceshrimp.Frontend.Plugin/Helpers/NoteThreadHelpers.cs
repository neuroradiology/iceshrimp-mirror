using Iceshrimp.Backend.Core.Helpers;
using Iceshrimp.Frontend.Plugin.Components.PublicPreview.Schemas;

namespace Iceshrimp.Frontend.Plugin.Helpers;

public static class NoteThreadHelpers
{
    public static List<PreviewNote> OrderAncestors(this List<PreviewNote> notes)
    {
        var final = new List<PreviewNote>();
        foreach (var note in notes)
        {
            if (note.ReplyId == null)
            {
                final.Insert(0, note);
                continue;
            }

            var parent = final.Find(p => p.Id == note.ReplyId);
            if (parent != null)
                final.Insert(final.IndexOf(parent) + 1, note);
            else
                final.Add(note);
        }

        return final;
    }

    public static List<PreviewNote> OrderDescendants(this List<PreviewNote> notes)
    {
        foreach (var note in notes)
        {
            var parent = notes.FirstOrDefault(p => p.Id == note.ReplyId);
            if (parent == null) continue;
            parent.Descendants ??= [];
            parent.Descendants.Add(note);
            note.Parent = parent;
        }

        foreach (var note in notes.Where(p => p.Descendants?.Count > 0))
        {
            note.Descendants = note.Descendants?
                                   .OrderBy(p => p.Id)
                                   .ToList()
                                   .PromoteBy(p => p.Reply != null && p.Reply.User.Id == p.User.Id);
        }

        notes.RemoveAll(p => p.Parent != null);
        return notes;
    }
}
