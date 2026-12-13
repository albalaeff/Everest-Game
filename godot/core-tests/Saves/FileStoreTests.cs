using Everest.Saves;
using Everest.Simulation;
using Everest.Simulation.Testing;
using Xunit;

namespace Everest.Saves.Tests;

public sealed class FileStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"everest-saves-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static ExpeditionSave Climbed(double seed, int steps)
    {
        var expedition = Expedition.Start(TestSlope.Scenario(seed, ["anna"]), [new TestSlope()]);
        expedition.Advance([new Walk("anna", Direction.Up)]);
        for (var step = 1; step < steps; step++)
        {
            expedition.Advance();
        }
        return expedition.Save();
    }

    [Fact]
    public void HasNothingBeforeAClimbIsSaved()
    {
        Assert.Null(new FileStore(_folder).Load());
    }

    [Fact]
    public void GivesBackTheClimbItKeptAndItGoesOnAsIfItHadNeverStopped()
    {
        var store = new FileStore(_folder);
        var save = Climbed(3, 200);

        store.Store(save);
        var loaded = new FileStore(_folder).Load();

        Assert.NotNull(loaded);
        Expect.SameJson(save, loaded);
        var resumed = Expedition.Resume(loaded, [new TestSlope()]);
        resumed.Advance();
        Assert.Equal(201, resumed.Step);
    }

    [Fact]
    public void KeepsOneClimbAClimbStartedOverOverwritesTheOld()
    {
        var store = new FileStore(_folder);

        store.Store(Climbed(3, 200));
        store.Store(Climbed(4, 10));

        Assert.Equal(10, store.Load()!.Step);
        Assert.Equal(["solo.json"], Directory.EnumerateFiles(_folder).Select(Path.GetFileName));
    }

    [Fact]
    public void KeepsTheGodModesClimbApartFromThePlayersOwn()
    {
        new FileStore(_folder).Store(Climbed(3, 200));
        new FileStore(_folder, FileStore.God).Store(Climbed(4, 10));

        Assert.Equal(200, new FileStore(_folder).Load()!.Step);
        Assert.Equal(10, new FileStore(_folder, FileStore.God).Load()!.Step);
    }

    [Fact]
    public void StartsAnewRatherThanFailOnASaveItCannotRead()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "solo.json"), "{\"scenario\": ");

        Assert.Null(new FileStore(_folder).Load());
    }

    [Fact]
    public void GoesOnUnsavedWhereItCannotWrite()
    {
        Directory.CreateDirectory(_folder);
        var blocked = Path.Combine(_folder, "a-file");
        File.WriteAllText(blocked, "not a folder");
        var store = new FileStore(Path.Combine(blocked, "saves"));

        store.Store(Climbed(3, 20));

        Assert.Null(store.Load());
    }
}
