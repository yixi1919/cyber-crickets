using NUnit.Framework;

public sealed class CoreDataTests
{
    [Test]
    public void NewSettingsHaveSafeDefaults()
    {
        var settings = new GameSettings();
        Assert.That(settings.bgmVolume, Is.EqualTo(1f));
        Assert.That(settings.sfxVolume, Is.EqualTo(1f));
    }

    [Test]
    public void PlayerSaveDataStartsAtCurrentSchemaVersion()
    {
        Assert.That(new PlayerSaveData().version, Is.EqualTo(1));
    }
}
