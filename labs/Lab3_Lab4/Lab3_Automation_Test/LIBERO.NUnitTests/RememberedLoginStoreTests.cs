using System.IO;
using LIBERO.Services.Auth;
using NUnit.Framework;

namespace LIBERO.NUnitTests;

[TestFixture]
public class RememberedLoginStoreTests
{
    private string _tempDir = string.Empty;
    private string _filePath = string.Empty;
    private FileRememberedLoginStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "LIBERO_NUnit_" + Guid.NewGuid().ToString("N"));
        _filePath = Path.Combine(_tempDir, "remembered-login.json");
        _store = new FileRememberedLoginStore(_filePath);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Test(Description = "UTCID01 - Save and Load persists only username (no password or token)")]
    [Category("Normal")]
    public void UTCID01_SaveAndLoad_PersistsOnlyUserName()
    {
        _store.Save("22520001");

        Assert.That(_store.Load(), Is.EqualTo("22520001"));
        var json = File.ReadAllText(_filePath);
        Assert.That(json, Does.Contain("22520001"));
        Assert.That(json.ToLowerInvariant(), Does.Not.Contain("password"));
        Assert.That(json.ToLowerInvariant(), Does.Not.Contain("token"));
    }

    [Test(Description = "UTCID02 - Save trims leading and trailing whitespace")]
    [Category("Normal")]
    public void UTCID02_Save_TrimsWhitespace()
    {
        _store.Save("  user@gmail.com  ");

        Assert.That(_store.Load(), Is.EqualTo("user@gmail.com"));
    }

    [Test(Description = "UTCID03 - Load returns null when storage file does not exist")]
    [Category("Abnormal")]
    public void UTCID03_Load_MissingFile_ReturnsNull()
    {
        Assert.That(File.Exists(_filePath), Is.False);
        Assert.That(_store.Load(), Is.Null);
    }

    [Test(Description = "UTCID04 - Load returns null gracefully when JSON file is corrupted")]
    [Category("Abnormal")]
    public void UTCID04_Load_CorruptedJson_ReturnsNull()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(_filePath, "{broken-json");

        Assert.That(_store.Load(), Is.Null);
    }

    [Test(Description = "UTCID05 - Saving blank or whitespace username clears existing file")]
    [Category("Boundary")]
    public void UTCID05_SaveBlank_ClearsStoredFile()
    {
        _store.Save("22520001");
        Assert.That(File.Exists(_filePath), Is.True);

        _store.Save("   ");

        Assert.That(File.Exists(_filePath), Is.False);
        Assert.That(_store.Load(), Is.Null);
    }

    [Test(Description = "UTCID06 - Clear removes saved username file")]
    [Category("Normal")]
    public void UTCID06_Clear_RemovesSavedFile()
    {
        _store.Save("NV0007");
        _store.Clear();

        Assert.That(File.Exists(_filePath), Is.False);
        Assert.That(_store.Load(), Is.Null);
    }
}
