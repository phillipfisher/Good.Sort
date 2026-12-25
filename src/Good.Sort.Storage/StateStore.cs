using Good.Sort.Core;

namespace Good.Sort.Storage;

public enum LoadProblem
{
    /// <summary>Neither the save nor its backup can be read. Both are kept as they are.</summary>
    Damaged,

    /// <summary>The save was made by a newer version. It is kept as it is.</summary>
    NewerVersion,
}

/// <summary>A saved game that could not be opened. Nothing was changed.</summary>
public sealed class StateLoadException(LoadProblem problem, Exception? inner = null)
    : Exception(problem == LoadProblem.NewerVersion ? "The saved game needs a newer version of Good Sort." : "The saved game could not be read.", inner)
{
    public LoadProblem Problem { get; } = problem;
}

public enum LoadKind
{
    /// <summary>The latest save.</summary>
    Current,

    /// <summary>A new player without any earlier data.</summary>
    New,

    /// <summary>The save was damaged and its backup is used. The very last steps may be missing.</summary>
    Recovered,

    /// <summary>
    /// The first save ever was never finished, but its data is complete. The player decides whether to use it; until then
    /// nothing is written.
    /// </summary>
    Unfinished,
}

public sealed record LoadedState(PlayerState State, LoadKind Kind);

/// <summary>
/// One player's save folder: state.json, its backup and a temporary file. A new save is written completely beside the old
/// one, then the old one becomes the backup and the new one takes its place, using only renames. At every moment at least
/// one complete save exists.
/// </summary>
public sealed class StateStore
{
    public const string FileName = "state.json";
    public const int MaxRecoveryFiles = 5;
    private const string RecoveryFolder = "recovery";
    private readonly IStateFiles _files;
    private readonly string _folder;
    private readonly string _primary;
    private readonly string _backup;
    private readonly string _temp;
    private readonly string _recovery;

    public StateStore(string folder, IStateFiles? files = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        _files = files ?? DiskStateFiles.Instance;
        _folder = folder;
        _primary = Path.Combine(folder, FileName);
        _backup = _primary + ".bak";
        _temp = _primary + ".tmp";
        _recovery = Path.Combine(folder, RecoveryFolder);
    }

    /// <summary>Reads the best save without changing or creating anything, for summaries. Null when there is none.</summary>
    public PlayerState? Peek(Guid profileId)
    {
        var primary = Examine(_primary, profileId);
        return primary.State ?? Examine(_backup, profileId).State;
    }

    /// <summary>Opens the save of this player and repairs what an interrupted or damaged write left behind.</summary>
    public LoadedState Load(Guid profileId)
    {
        var primary = Examine(_primary, profileId);
        var backup = Examine(_backup, profileId);
        if (primary.Newer || backup.Newer)
        {
            // Going on would sooner or later overwrite the newer file.
            throw new StateLoadException(LoadProblem.NewerVersion, primary.Error ?? backup.Error);
        }

        if (primary.State is { } current && (backup.State is null || backup.State.Revision <= current.Revision))
        {
            TryDeleteTemp();
            return new LoadedState(current, LoadKind.Current);
        }

        if (backup.State is { } older)
        {
            // Without a primary the write stopped between its two renames: that save was never confirmed, so nothing is lost.
            var interrupted = !primary.Exists;
            if (primary.Exists)
            {
                KeepForRecovery(_primary);
            }

            WriteTemp(older);
            _files.Replace(_temp, _primary);
            _files.SyncFolder(_folder);
            return new LoadedState(older, interrupted ? LoadKind.Current : LoadKind.Recovered);
        }

        if (primary.Exists || backup.Exists || _files.List(_recovery).Count > 0)
        {
            throw new StateLoadException(LoadProblem.Damaged, primary.Error ?? backup.Error);
        }

        var temp = Examine(_temp, profileId);
        if (temp.Newer)
        {
            throw new StateLoadException(LoadProblem.NewerVersion, temp.Error);
        }

        // An incomplete first write never held anything that was confirmed to the player.
        return temp.State is { } unfinished
            ? new LoadedState(unfinished, LoadKind.Unfinished)
            : new LoadedState(new PlayerState { ProfileId = profileId }, LoadKind.New);
    }

    /// <summary>Stores a state durably or throws. After an exception the previous save is still complete on disk.</summary>
    public void Save(PlayerState state)
    {
        _files.CreateFolder(_folder);
        WriteTemp(state);
        if (_files.Exists(_primary))
        {
            _files.Replace(_primary, _backup);
        }

        _files.Replace(_temp, _primary);
        _files.SyncFolder(_folder);
    }

    private void WriteTemp(PlayerState state) => _files.WriteDurable(_temp, StateJson.Write(state));

    private (bool Exists, PlayerState? State, bool Newer, Exception? Error) Examine(string path, Guid profileId)
    {
        if (!_files.Exists(path))
        {
            return default;
        }

        try
        {
            return (true, StateJson.Parse(_files.Read(path, StrictJson.MaxBytes), profileId), false, null);
        }
        catch (UnsupportedVersionException ex)
        {
            return (true, null, true, ex);
        }
        catch (InvalidDataFormatException ex)
        {
            return (true, null, false, ex);
        }
    }

    /// <summary>Moves a damaged save aside. With too many of them the oldest goes; they are evidence, not saves.</summary>
    private void KeepForRecovery(string path)
    {
        _files.CreateFolder(_recovery);
        var kept = _files.List(_recovery).OrderBy(f => f, StringComparer.Ordinal).ToList();
        foreach (var old in kept.Take(Math.Max(0, kept.Count - MaxRecoveryFiles + 1)))
        {
            _files.Delete(old);
        }

        var last = kept.Count == 0 ? 0 : int.TryParse(Path.GetFileNameWithoutExtension(kept[^1]), System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : kept.Count;
        _files.Replace(path, Path.Combine(_recovery, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{last + 1:D6}.json")));
    }

    private void TryDeleteTemp()
    {
        try
        {
            if (_files.Exists(_temp))
            {
                _files.Delete(_temp);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It is ignored anyway and replaced by the next save.
        }
    }
}
