using System;
using System.Collections.Generic;
using System.Linq;
using HitSpark.Models;
using HitSpark.Rendering;
using HitSpark.Services;

namespace HitSpark.Presets;

/// <summary>
/// Knows every preset (built-in and the user's), which one is active, and keeps a compiled copy
/// of it for the renderer. Editing a user preset calls <see cref="MarkDirty"/>, which recompiles
/// on the next frame so changes show up live.
/// The active preset is the one set for the content you're in when content presets are on and
/// one is set for it, else the one set for your job when job presets are on, otherwise the
/// default (<see cref="Configuration.ActivePresetId"/>).
/// </summary>
/// <summary>Why the active preset is the one in use.</summary>
public enum PresetSource
{
    Default,
    Content,
    Job,
}

public sealed class PresetService
{
    private readonly ConfigurationService configService;
    private bool dirty = true;

    public CompiledPreset Compiled { get; private set; } = null!;
    public Preset Active { get; private set; } = null!;

    /// <summary>The kind of content you're in, refreshed every frame.</summary>
    public ContentKind Content { get; private set; } = ContentKind.Overworld;

    /// <summary>Your job (a base class counts as its job), refreshed every frame; 0 when unknown.</summary>
    public uint Job { get; private set; }

    /// <summary>Where <see cref="Active"/> comes from.</summary>
    public PresetSource Source { get; private set; }

    /// <summary>True when <see cref="Active"/> comes from the preset set for <see cref="Content"/>.</summary>
    public bool ActiveFromContent => Source == PresetSource.Content;

    /// <summary>True when <see cref="Active"/> comes from the preset set for <see cref="Job"/>.</summary>
    public bool ActiveFromJob => Source == PresetSource.Job;

    /// <summary>The preset used wherever no content preset applies.</summary>
    public Preset Default => Find(Config.ActivePresetId) ?? BuiltInPresets.All.First(p => p.Id == BuiltInPresets.DefaultId);

    /// <summary>Raised after the compiled preset changes, so renderers can pick it up.</summary>
    public event Action<CompiledPreset>? Changed;

    public PresetService(ConfigurationService configService)
    {
        this.configService = configService;

        var filled = false;
        foreach (var preset in Config.UserPresets)
            filled |= BuiltInPresets.FillMissing(preset);
        if (filled) configService.Save();

        ColorAssist.Configure(Config.ColorVision, Config.ColorAssistStrength);
        Resolve();
        Recompile();
    }

    private Configuration Config => configService.Configuration;

    public IEnumerable<Preset> All => BuiltInPresets.All.Concat(Config.UserPresets);

    public Preset? Find(string id) => All.FirstOrDefault(p => p.Id == id);

    /// <summary>
    /// Puts a preset in use right here: it replaces the preset set for the content you're in when
    /// that is what's showing, otherwise it becomes the default.
    /// </summary>
    public void Activate(Preset preset)
    {
        switch (Source)
        {
            case PresetSource.Content:
                Config.ContentPresets[Content] = preset.Id;
                break;
            case PresetSource.Job:
                Config.JobPresets[Job] = preset.Id;
                break;
            default:
                Config.ActivePresetId = preset.Id;
                break;
        }

        Commit();
    }

    /// <summary>Makes a preset the default, used wherever no content preset applies.</summary>
    public void SetDefault(Preset preset)
    {
        Config.ActivePresetId = preset.Id;
        Commit();
    }

    /// <summary>The preset set for a kind of content, or null when it uses the default.</summary>
    public Preset? ContentPreset(ContentKind kind)
        => Config.ContentPresets.TryGetValue(kind, out var id) ? Find(id) : null;

    /// <summary>Sets the preset for a kind of content; null makes it use the default again.</summary>
    public void SetContentPreset(ContentKind kind, Preset? preset)
    {
        if (preset is null)
            Config.ContentPresets.Remove(kind);
        else
            Config.ContentPresets[kind] = preset.Id;
        Commit();
    }

    public void SetContentPresetsEnabled(bool enabled)
    {
        Config.ContentPresetsEnabled = enabled;
        Commit();
    }

    /// <summary>The preset set for a job, or null when it uses the default.</summary>
    public Preset? JobPreset(uint job)
        => Config.JobPresets.TryGetValue(job, out var id) ? Find(id) : null;

    /// <summary>Sets the preset for a job; null makes it use the default again.</summary>
    public void SetJobPreset(uint job, Preset? preset)
    {
        if (preset is null)
            Config.JobPresets.Remove(job);
        else
            Config.JobPresets[job] = preset.Id;
        Commit();
    }

    public void SetJobPresetsEnabled(bool enabled)
    {
        Config.JobPresetsEnabled = enabled;
        Commit();
    }

    private void Commit()
    {
        configService.Save();
        Resolve();
        MarkDirty();
    }

    public Preset Duplicate(Preset source)
    {
        var copy = source.Clone();
        copy.Id = Guid.NewGuid().ToString("N");
        copy.Name = UniqueName(source.Name + " copy");
        copy.BasedOn = source.IsBuiltIn ? source.Name : source.BasedOn;
        copy.Author = string.Empty;
        Config.UserPresets.Add(copy);
        configService.Save();
        return copy;
    }

    public void Rename(Preset preset, string name)
    {
        if (preset.IsBuiltIn) return;
        name = name.Trim();
        if (name.Length == 0) return;
        preset.Name = name.Length > 40 ? name[..40] : name;
        configService.Save();
        MarkDirty();
    }

    public void Delete(Preset preset)
    {
        if (preset.IsBuiltIn) return;
        Config.UserPresets.RemoveAll(p => p.Id == preset.Id);
        if (Config.ActivePresetId == preset.Id)
            Config.ActivePresetId = BuiltInPresets.DefaultId;
        foreach (var kind in Config.ContentPresets.Where(r => r.Value == preset.Id).Select(r => r.Key).ToList())
            Config.ContentPresets.Remove(kind);
        foreach (var job in Config.JobPresets.Where(r => r.Value == preset.Id).Select(r => r.Key).ToList())
            Config.JobPresets.Remove(job);
        Config.PresetSoundProfiles.Remove(preset.Id);
        Commit();
    }

    public Preset Import(Preset preset)
    {
        preset.Name = UniqueName(preset.Name);
        Config.UserPresets.Add(preset);
        configService.Save();
        return preset;
    }

    public void MarkDirty() => dirty = true;

    /// <summary>
    /// Called once per frame: follows the content you're in (switching preset when it has its own),
    /// and recompiles only when something changed.
    /// </summary>
    public void Update()
    {
        if (Plugin.ClientState.IsLoggedIn)
        {
            var content = ContentDetector.Current();
            var job = GameSheets.JobKey(Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0);

            // Between zones the player can briefly read as no job: keep the last one.
            if (job == 0) job = Job;

            if (content != Content || job != Job)
            {
                var why = content != Content ? $"entered {ContentKindInfo.Name(content)}" : $"switched to {GameSheets.JobAbbreviation(job)}";
                Content = content;
                Job = job;
                var before = Active;
                Resolve();
                if (Active != before)
                {
                    Plugin.Log.Info("{Why}: using preset {Name}", why, Active.Name);
                    dirty = true;
                }
            }
        }

        if (!dirty) return;
        Recompile();
    }

    /// <summary>The preset for the content you're in wins, then your job's, then the default.</summary>
    private void Resolve()
    {
        if (Config.ContentPresetsEnabled && ContentPreset(Content) is { } forContent)
        {
            Source = PresetSource.Content;
            Active = forContent;
        }
        else if (Config.JobPresetsEnabled && Job != 0 && JobPreset(Job) is { } forJob)
        {
            Source = PresetSource.Job;
            Active = forJob;
        }
        else
        {
            Source = PresetSource.Default;
            Active = Default;
        }
    }

    private void Recompile()
    {
        dirty = false;
        try
        {
            Compiled = CompiledPreset.From(Active);
            Changed?.Invoke(Compiled);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Could not compile preset {Name}", Active.Name);
        }
    }

    private string UniqueName(string name)
    {
        var baseName = name.Length > 34 ? name[..34] : name;
        var candidate = baseName;
        var n = 2;
        while (All.Any(p => string.Equals(p.Name, candidate, StringComparison.OrdinalIgnoreCase)))
            candidate = $"{baseName} {n++}";
        return candidate;
    }
}
