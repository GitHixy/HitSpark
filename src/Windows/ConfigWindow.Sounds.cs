using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility.Raii;
using HitSpark.Models;
using HitSpark.Services;
using HitSpark.UI;

namespace HitSpark.Windows;

/// <summary>
/// The Sounds page: sound profiles, each a sound file per category of your own combat text.
/// Which profile plays is set per preset, with the speaker button in the preset list.
/// </summary>
public partial class ConfigWindow
{
    /// <summary>The categories that usually get a sound; the rest wait behind "Show all categories".</summary>
    private static readonly Category[] CoreSoundCategories =
    [
        Category.CriticalHit,
        Category.DirectHit,
        Category.CriticalDirectHit,
        Category.CriticalHeal,
        Category.PositionalHit,
        Category.PositionalMiss,
        Category.CriticalDamageTaken,
    ];

    private string? lastSoundFolder;
    private string? editingSoundProfileId;
    private string soundProfileName = string.Empty;
    private string? soundProfileNameFor;

    private SoundService Sounds => plugin.Sounds;

    private void DrawSounds()
    {
        Theme.SectionHeader("Sounds", FontAwesomeIcon.VolumeUp);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X);
        ImGui.TextColored(Theme.TextMuted,
            "Plays a sound file of your choice when your own combat text appears: your crits and direct hits, " +
            "your heals, positionals you land or miss, damage you take. Other players' numbers never play sounds. " +
            "Sounds work whether HitSpark, the game or nobody draws the text, so a category set to Hidden can still have one.");
        ImGui.PopTextWrapPos();
        ImGui.Dummy(new Vector2(0, 4));

        DrawSoundSettings();

        ImGui.Dummy(new Vector2(0, 8));
        var profile = DrawSoundProfiles();

        ImGui.Dummy(new Vector2(0, 8));
        Theme.SectionHeader($"Sounds of \"{profile.Name}\"", FontAwesomeIcon.Music);
        ImGui.TextColored(Theme.TextFaint, "WAV or MP3, up to 10 seconds.");

        var all = Config.SoundShowAllCategories;
        Row("Show all categories");
        if (Theme.Toggle("##soundAll", ref all))
        {
            Config.SoundShowAllCategories = all;
            ConfigService.Save();
        }

        ImGui.SameLine(0, 8);
        Theme.HelpMarker("Also lists hits, auto-attacks, damage over time, heals, avoidance, status effects, EXP, loot and the rest. " +
                         "A sound set there keeps playing when the list is short again.");

        if (!Config.SoundShowAllCategories)
        {
            // The short list, plus any other category that already has a sound, so nothing plays unseen.
            var shown = CoreSoundCategories
                .Concat(CategoryInfo.Ordered.Where(c => !CoreSoundCategories.Contains(c) && profile.Sounds.ContainsKey(c)))
                .ToList();
            DrawSoundTable(profile, "core", shown);
            return;
        }

        foreach (var group in Enum.GetValues<CategoryGroup>())
        {
            ImGui.Dummy(new Vector2(0, 6));
            using (new Theme.FontScale(0.82f))
                ImGui.TextColored(Theme.GoldDim, CategoryInfo.GroupName(group).ToUpperInvariant());
            DrawSoundTable(profile, group.ToString(), CategoryInfo.Ordered.Where(c => CategoryInfo.Group(c) == group));
        }
    }

    private void DrawSoundTable(SoundProfile profile, string id, System.Collections.Generic.IEnumerable<Category> categories)
    {
        ImGui.Dummy(new Vector2(0, 2));
        using var table = ImRaii.Table($"##sounds{id}", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.PadOuterX);
        if (!table) return;

        ImGui.TableSetupColumn("On", ImGuiTableColumnFlags.WidthFixed, 44f);
        ImGui.TableSetupColumn("Category", ImGuiTableColumnFlags.WidthStretch, 1.3f);
        ImGui.TableSetupColumn("File", ImGuiTableColumnFlags.WidthStretch, 2f);
        ImGui.TableSetupColumn("Volume", ImGuiTableColumnFlags.WidthFixed, 110f);

        foreach (var category in categories)
            DrawSoundRow(profile, category);
    }

    private void DrawSoundSettings()
    {
        var enabled = Config.SoundsEnabled;
        Row("Play sounds");
        if (Theme.Toggle("##soundsEnabled", ref enabled))
        {
            Config.SoundsEnabled = enabled;
            ConfigService.Save();
        }

        using (ImRaii.Disabled(!Config.SoundsEnabled))
        {
            var volume = Config.SoundVolume * 100f;
            Row("Volume");
            if (Theme.Slider("##soundVolume", ref volume, 0f, 100f, "%.0f%%", ControlWidth))
            {
                Config.SoundVolume = volume / 100f;
                saveAt = plugin.Now + 1.0;
            }

            var follow = Config.SoundFollowGameVolume;
            Row("Follow game volume");
            if (Theme.Toggle("##soundFollowGame", ref follow))
            {
                Config.SoundFollowGameVolume = follow;
                ConfigService.Save();
            }

            ImGui.SameLine(0, 8);
            Theme.HelpMarker("Scales with the game's master and sound effects volume, and stays silent when either is muted.");
            if (Config.SoundFollowGameVolume)
            {
                ImGui.SameLine(0, 10);
                ImGui.TextColored(Theme.TextFaint, $"game: {SoundService.GameSfxVolume() * 100f:0}%");
            }

            var gap = (float)Config.SoundMinIntervalMs;
            Row("Minimum gap");
            if (Theme.Slider("##soundGap", ref gap, 0f, 1000f, "%.0f ms", ControlWidth))
            {
                Config.SoundMinIntervalMs = (int)MathF.Round(gap / 10f) * 10;
                saveAt = plugin.Now + 1.0;
            }

            ImGui.SameLine(0, 8);
            Theme.HelpMarker("Shortest time between two sounds. Keeps an area attack that crits on ten enemies from playing ten times. " +
                             "When a positional has a sound, it plays instead of the hit's own sound.");
        }

        if (Sounds.DeviceError is { } error)
        {
            ImGui.Dummy(new Vector2(0, 4));
            Theme.Callout(FontAwesomeIcon.ExclamationTriangle, "No audio output",
                $"HitSpark couldn't open your sound device: {error}. It tries again on the next sound.", Theme.Warn);
        }
    }

    /// <summary>Picks, creates, renames and deletes profiles. Returns the one being edited.</summary>
    private SoundProfile DrawSoundProfiles()
    {
        Theme.SectionHeader("Profiles", FontAwesomeIcon.LayerGroup);
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X);
        ImGui.TextColored(Theme.TextMuted,
            "A profile is a set of sounds. Each preset plays the profile linked to it (the speaker button in Presets), " +
            "or Default. Presets switch on their own by content and by job, and their sounds follow them.");
        ImGui.PopTextWrapPos();
        ImGui.Dummy(new Vector2(0, 2));

        // The preset in use and its profile, linkable right here as well.
        var active = plugin.Presets.Active;
        var playing = Sounds.ActiveProfile();
        Row("Playing now");
        ImGui.SetNextItemWidth(ControlWidth);
        using (var combo = ImRaii.Combo("##playingProfile", playing.Name))
        {
            if (combo)
            {
                foreach (var p in Sounds.Profiles)
                {
                    if (ImGui.Selectable($"{p.Name}##{p.Id}", p == playing))
                        Sounds.LinkPreset(active.Id, p);
                }
            }
        }

        ImGui.SameLine(0, 8);
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextFaint, $"for {active.Name}, the preset in use");

        var profile = Sounds.FindProfile(editingSoundProfileId) ?? playing;
        editingSoundProfileId = profile.Id;

        Row("Edit profile");
        ImGui.SetNextItemWidth(ControlWidth);
        using (var combo = ImRaii.Combo("##soundProfile", profile.Name))
        {
            if (combo)
            {
                foreach (var p in Sounds.Profiles)
                {
                    if (ImGui.Selectable($"{p.Name}##{p.Id}", p == profile))
                        editingSoundProfileId = p.Id;
                }
            }
        }

        ImGui.SameLine(0, 6);
        if (Theme.IconButton("##newProfile", FontAwesomeIcon.Plus, "New empty profile", null, false, 28f))
            editingSoundProfileId = Sounds.CreateProfile().Id;

        ImGui.SameLine(0, 4);
        if (Theme.IconButton("##copyProfile", FontAwesomeIcon.Copy, "Duplicate this profile", null, false, 28f))
            editingSoundProfileId = Sounds.CreateProfile(profile).Id;

        ImGui.SameLine(0, 4);
        using (ImRaii.Disabled(profile.IsDefault))
        {
            if (Theme.IconButton("##deleteProfile", FontAwesomeIcon.Trash,
                    profile.IsDefault ? "Default can't be deleted" : "Delete this profile (hold Shift). Presets and jobs linked to it go back to Default.",
                    Theme.Bad, false, 28f) && ImGui.GetIO().KeyShift)
            {
                Sounds.DeleteProfile(profile);
                editingSoundProfileId = null;
                return Sounds.ActiveProfile();
            }
        }

        if (soundProfileNameFor != profile.Id)
        {
            soundProfileNameFor = profile.Id;
            soundProfileName = profile.Name;
        }

        Row("Name");
        ImGui.SetNextItemWidth(ControlWidth);
        ImGui.InputText("##soundProfileName", ref soundProfileName, 40);
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            Sounds.RenameProfile(profile, soundProfileName);
            soundProfileName = profile.Name;
        }

        return profile;
    }

    private void DrawSoundRow(SoundProfile profile, Category category)
    {
        using var id = ImRaii.PushId((int)category);
        profile.Sounds.TryGetValue(category, out var cue);
        var hasFile = cue is { FilePath.Length: > 0 };

        ImGui.TableNextRow();

        ImGui.TableNextColumn();
        using (ImRaii.Disabled(!hasFile))
        {
            var on = cue?.Enabled ?? false;
            if (Theme.Toggle("##on", ref on) && cue is not null)
            {
                cue.Enabled = on;
                ConfigService.Save();
            }
        }

        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(hasFile && cue!.Enabled ? Theme.Text : Theme.TextMuted, CategoryInfo.Name(category));

        ImGui.TableNextColumn();
        if (Theme.IconButton("##pick", FontAwesomeIcon.FolderOpen, "Choose a sound file", null, false, 26f))
            PickSound(profile, category);

        ImGui.SameLine(0, 4);
        using (ImRaii.Disabled(!hasFile))
        {
            if (Theme.IconButton("##play", FontAwesomeIcon.Play, "Play it", Theme.Good, false, 26f) && cue is not null)
            {
                Sounds.Reload(cue.FilePath);
                Sounds.Test(cue);
            }

            ImGui.SameLine(0, 4);
            if (Theme.IconButton("##clear", FontAwesomeIcon.Times, "Remove the sound", Theme.Bad, false, 26f))
            {
                profile.Sounds.Remove(category);
                ConfigService.Save();
                return;
            }
        }

        ImGui.SameLine(0, 8);
        ImGui.AlignTextToFramePadding();
        if (!hasFile)
        {
            ImGui.TextColored(Theme.TextFaint, "No sound");
        }
        else
        {
            var problem = Sounds.Problem(cue!.FilePath, out var seconds);
            var name = Path.GetFileName(cue.FilePath);
            if (problem is null)
                ImGui.TextColored(Theme.TextMuted, $"{name}  ({seconds:0.0}s)");
            else
                ImGui.TextColored(problem == "Loading..." ? Theme.TextFaint : Theme.Bad, $"{name}: {problem}");

            if (ImGui.IsItemHovered())
                Theme.Tooltip(cue.FilePath);
        }

        ImGui.TableNextColumn();
        using (ImRaii.Disabled(!hasFile))
        {
            var volume = (cue?.Volume ?? 1f) * 100f;
            if (Theme.Slider("##volume", ref volume, 0f, 100f, "%.0f%%", 100f) && cue is not null)
            {
                cue.Volume = volume / 100f;
                saveAt = plugin.Now + 1.0;
            }
        }
    }

    private void PickSound(SoundProfile profile, Category category)
    {
        var start = lastSoundFolder
                    ?? Sounds.Profiles.SelectMany(p => p.Sounds.Values)
                        .Select(c => Path.GetDirectoryName(c.FilePath))
                        .FirstOrDefault(d => !string.IsNullOrEmpty(d) && Directory.Exists(d))
                    ?? Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);

        fileDialog.OpenFileDialog($"Sound for {CategoryInfo.Name(category)} ({profile.Name})", "Sound files{.wav,.mp3}", (ok, paths) =>
        {
            if (!ok || paths.Count == 0 || string.IsNullOrEmpty(paths[0])) return;

            var path = paths[0];
            lastSoundFolder = Path.GetDirectoryName(path);

            if (!profile.Sounds.TryGetValue(category, out var cue))
            {
                cue = new SoundCue();
                profile.Sounds[category] = cue;
            }

            cue.FilePath = path;
            cue.Enabled = true;
            ConfigService.Save();

            Sounds.Reload(path);
            Sounds.Test(cue);
        }, 1, start, false);
    }
}
