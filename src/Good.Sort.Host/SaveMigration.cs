using Good.Family.Client;
using Good.Family.Core;
using Good.Frame.Players;
using Good.Sort.Core;
using Good.Sort.Storage;

namespace Good.Sort.Host;

/// <summary>
/// Gives the save of the local player to a shared one. A Good Sort save contains its owner's ID, so a renamed folder alone
/// would be refused. A copy with the new owner is prepared and checked in a staging folder first; Good.Frame's PlayerFolders
/// then does every rename and conflict check, and the original is set aside, never deleted.
/// </summary>
public sealed class SaveMigration(string root, TimeProvider? time = null)
{
    private readonly PlayerFolders _folders = new(root, null, time);

    /// <summary>
    /// Safe to repeat after an interruption at any point. A full or failing disk is reported as a store failure, which the
    /// shared screens show together with "Try again".
    /// </summary>
    public MigrationResult Migrate(MigrationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            return MigrateFiles(request);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new FamilyStoreException(FamilyStoreError.StorageFailure, "The saved game could not be moved to this player yet. Nothing was changed.", ex);
        }
    }

    private MigrationResult MigrateFiles(MigrationRequest request)
    {
        // Good Sort never had saves without a player.
        if (request.FromProfileId is not { } from || from == request.ToProfileId || _folders.Find(from) is not { } source)
        {
            return MigrationResult.Completed;
        }

        var to = request.ToProfileId;
        var target = _folders.Find(to);
        PlayerState moved;
        try
        {
            moved = new StateStore(source).Load(from).State with { ProfileId = to };
        }
        catch (StateLoadException)
        {
            // It cannot be rewritten, but the player must learn about it instead of seeing a game without progress. The
            // unchanged files move to the new player, where opening them reports the problem.
            return _folders.Migrate(request);
        }

        if (target is not null && IsSame(target, moved))
        {
            // The app stopped after the new save was in place and before the original was set aside.
            return SetAside(from, to);
        }

        if (target is not null && request.Resolution == MigrationResolution.None)
        {
            return MigrationResult.Conflict;
        }

        if (request.Resolution == MigrationResolution.KeepTarget && target is not null)
        {
            return SetAside(from, to);
        }

        var staging = Path.Combine(root, "staging");
        if (Directory.Exists(staging))
        {
            // Only ever a copy that was not finished.
            Directory.Delete(staging, recursive: true);
        }

        var store = new StateStore(staging);
        store.Save(moved);
        if (store.Load(to).State.Revision != moved.Revision)
        {
            throw new IOException("The copied save could not be verified.");
        }

        var staged = new PlayerFolders(root, staging, time);
        var result = staged.Migrate(new MigrationRequest(null, to, request.Resolution));
        return result == MigrationResult.Completed ? SetAside(from, to) : result;
    }

    private static bool IsSame(string folder, PlayerState expected)
    {
        try
        {
            return new StateStore(folder).Peek(expected.ProfileId) is { } state && StateJson.Write(state).AsSpan().SequenceEqual(StateJson.Write(expected));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The target already holds the save to use, so "keep the target" moves the original to the kept folder.</summary>
    private MigrationResult SetAside(Guid from, Guid to) => _folders.Migrate(new MigrationRequest(from, to, MigrationResolution.KeepTarget));
}
