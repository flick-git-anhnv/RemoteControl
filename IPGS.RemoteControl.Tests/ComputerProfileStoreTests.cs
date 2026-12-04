using IPGS.RemoteControl.CcuClient;
using Xunit;

namespace IPGS.RemoteControl.Tests;

[Trait("Cluster", "C08-DeviceMgmt")]
public class ComputerProfileStoreTests : IDisposable
{
    private readonly string _tempFile;
    private readonly ComputerProfileStore _store;

    public ComputerProfileStoreTests()
    {
        _tempFile = Path.Combine(Path.GetTempPath(), $"profiles_test_{Guid.NewGuid():N}.json");
        _store = new ComputerProfileStore(_tempFile);
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(_tempFile)) File.Delete(_tempFile);
        }
        catch { /* ignored */ }
    }

    [Fact]
    public void Save_NewProfile_AssignsIdAndPersists()
    {
        var profile = new ComputerProfile
        {
            Name = "ZCU Test 1",
            Host = "192.168.1.100",
            Port = 17600,
            Token = "TestToken12345"
        };

        var saved = _store.Save(profile);

        Assert.NotNull(saved.Id);
        Assert.NotEmpty(saved.Id);
        Assert.Equal("ZCU Test 1", saved.Name);

        var retrieved = _store.GetById(saved.Id);
        Assert.NotNull(retrieved);
        Assert.Equal("192.168.1.100", retrieved.Host);
    }

    [Fact]
    public void SaveMany_AddsNewAndMergesSameHostPort_PersistsAll()
    {
        _store.Save(new ComputerProfile { Name = "Cũ", Host = "192.168.1.10", Port = 17600, Token = "old" });

        _store.SaveMany(new[]
        {
            new ComputerProfile { Name = "PC1", Host = "192.168.1.10", Port = 17600, Token = "new", SshUsername = "kztek", SshPassword = "pw" },
            new ComputerProfile { Name = "PC2", Host = "192.168.1.11", Port = 17600, TlsCertFingerprint = "AB12" },
        });

        var reloaded = new ComputerProfileStore(_tempFile).GetAll();
        Assert.Equal(2, reloaded.Count);
        var merged = Assert.Single(reloaded, p => p.Host == "192.168.1.10");
        Assert.Equal("PC1", merged.Name);
        Assert.Equal("new", merged.Token);
        Assert.Equal("pw", merged.SshPassword);   // mã hoá khi lưu, giải mã khi đọc lại
        Assert.Equal("AB12", Assert.Single(reloaded, p => p.Host == "192.168.1.11").TlsCertFingerprint);
    }

    [Fact]
    public void MarkAgentRemoved_ClearsTokenAndPinnedFingerprint_KeepsSsh()
    {
        var p = _store.Save(new ComputerProfile
        {
            Name = "PC1", Host = "192.168.1.5", Port = 17600, Token = "tok",
            SshUsername = "kztek", SshPassword = "pw", TlsCertFingerprint = "ABCD"
        });

        Assert.True(_store.MarkAgentRemoved(p.Id));
        Assert.False(_store.MarkAgentRemoved("khong-ton-tai"));

        var reloaded = Assert.Single(new ComputerProfileStore(_tempFile).GetAll());
        Assert.Equal("", reloaded.Token);
        Assert.Null(reloaded.TlsCertFingerprint);
        Assert.Equal("192.168.1.5", reloaded.Host);
        Assert.Equal("kztek", reloaded.SshUsername);
        Assert.Equal("pw", reloaded.SshPassword);
    }

    [Fact]
    public void DeleteMany_RemovesOnlyGivenIds_AndPersists()
    {
        var a = _store.Save(new ComputerProfile { Name = "A", Host = "192.168.1.1" });
        var b = _store.Save(new ComputerProfile { Name = "B", Host = "192.168.1.2" });
        var c = _store.Save(new ComputerProfile { Name = "C", Host = "192.168.1.3" });

        int removed = _store.DeleteMany(new[] { a.Id, c.Id.ToUpperInvariant(), "khong-ton-tai" });

        Assert.Equal(2, removed);
        var reloaded = new ComputerProfileStore(_tempFile).GetAll();
        Assert.Equal(b.Id, Assert.Single(reloaded).Id);
        Assert.Equal(0, _store.DeleteMany(Array.Empty<string>()));
    }

    [Fact]
    public void Save_ExistingProfile_PreservesTlsCertFingerprint()
    {
        var profile = new ComputerProfile
        {
            Name = "ZCU TLS Machine",
            Host = "192.168.1.200",
            Port = 17600,
            Token = "SecToken123",
            TlsCertFingerprint = "SHA256:ABCDEF1234567890"
        };

        var saved = _store.Save(profile);
        Assert.Equal("SHA256:ABCDEF1234567890", saved.TlsCertFingerprint);

        // Update profile with updated name and ensure TlsCertFingerprint is preserved (audit F-NEW-1)
        saved.Name = "ZCU TLS Machine Renamed";
        saved.TlsCertFingerprint = "SHA256:UPDATED99999";
        var updated = _store.Save(saved);

        Assert.Equal("ZCU TLS Machine Renamed", updated.Name);
        Assert.Equal("SHA256:UPDATED99999", updated.TlsCertFingerprint);

        // Reload store from disk
        var reloadedStore = new ComputerProfileStore(_tempFile);
        var loaded = reloadedStore.GetById(saved.Id);
        Assert.NotNull(loaded);
        Assert.Equal("SHA256:UPDATED99999", loaded.TlsCertFingerprint);
    }

    [Fact]
    public void UpdateTlsFingerprint_WhenEmpty_UpdatesAndPersists()
    {
        var profile = new ComputerProfile
        {
            Name = "ZCU TOFU Target",
            Host = "192.168.1.50",
            Port = 17600,
            Token = "SecToken123",
            TlsCertFingerprint = null // Not set yet (TOFU)
        };

        _store.Save(profile);

        // Simulate TOFU callback from connection
        _store.UpdateTlsFingerprint("192.168.1.50", 17600, "SHA256:TOFU_FINGERPRINT_123");

        var retrieved = _store.GetAll().First(p => p.Host == "192.168.1.50");
        Assert.Equal("SHA256:TOFU_FINGERPRINT_123", retrieved.TlsCertFingerprint);

        // Subsequent update when already set should not overwrite
        _store.UpdateTlsFingerprint("192.168.1.50", 17600, "SHA256:DIFFERENT");
        var afterSecond = _store.GetAll().First(p => p.Host == "192.168.1.50");
        Assert.Equal("SHA256:TOFU_FINGERPRINT_123", afterSecond.TlsCertFingerprint);
    }

    [Fact]
    public void Delete_RemovesProfileFromStore()
    {
        var profile = new ComputerProfile
        {
            Name = "To Delete",
            Host = "10.0.0.1",
            Port = 17600
        };

        var saved = _store.Save(profile);
        Assert.NotNull(_store.GetById(saved.Id));

        var deleted = _store.Delete(saved.Id);
        Assert.True(deleted);
        Assert.Null(_store.GetById(saved.Id));
    }
}
