using System;
using System.Text;
using NUnit.Framework;

/// <summary>Saves made under the game's old name are read back exactly (RenamedGameImport).</summary>
public class RenamedGameImportTests
{
    [Test]
    public void DecodesEveryKindOfSavedValue()
    {
        Assert.IsTrue(RenamedGameImport.TryDecode("scamsense_progress_v1_ab-12_h1798296781", 3, Encoding.UTF8.GetBytes("{\"name\":\"Niño\"}\0"), out var key, out var value));
        Assert.AreEqual("scamsense_progress_v1_ab-12", key);
        Assert.AreEqual("{\"name\":\"Niño\"}", value);
        Assert.IsTrue(RenamedGameImport.TryDecode("set_full_h1", 4, BitConverter.GetBytes(1), out _, out value));
        Assert.AreEqual(1, value);
        Assert.IsTrue(RenamedGameImport.TryDecode("set_music_h2435997689", 4, BitConverter.GetBytes(0.35), out key, out value));
        Assert.AreEqual("set_music", key);
        Assert.AreEqual(0.35f, value);
    }

    [Test]
    public void SkipsUnitysOwnValues()
    {
        Assert.IsFalse(RenamedGameImport.TryDecode("Screenmanager Resolution Width_h182942802", 4, BitConverter.GetBytes(1920), out _, out _));
        Assert.IsFalse(RenamedGameImport.TryDecode("unity.player_sessionid_h1351336811", 3, new byte[] { 49, 0 }, out _, out _));
    }
}
