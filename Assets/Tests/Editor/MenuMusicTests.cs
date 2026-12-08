using NUnit.Framework;
using UnityEngine;

public class MenuMusicTests
{
    [Test]
    public void MenuMusic_IsAudible_NotClipped_AndLoopsWithoutAClick()
    {
        float[] d = MenuMusic.Samples();
        Assert.AreEqual(48 * MenuMusic.Rate * 2, d.Length);
        double sum = 0;
        float peak = 0f, biggestStep = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            Assert.IsFalse(float.IsNaN(d[i]));
            sum += d[i] * d[i];
            peak = Mathf.Max(peak, Mathf.Abs(d[i]));
            if (i >= 2) biggestStep = Mathf.Max(biggestStep, Mathf.Abs(d[i] - d[i - 2]));
        }
        Assert.LessOrEqual(peak, 0.81f);
        float loudness = Mathf.Sqrt((float)(sum / d.Length));
        Debug.Log($"Menu music loudness {loudness:0.000}, biggest step {biggestStep:0.000}");
        Assert.Greater(loudness, 0.05f);
        for (int side = 0; side < 2; side++)
            Assert.LessOrEqual(Mathf.Abs(d[side] - d[d.Length - 2 + side]), biggestStep, "The end meets the start");
    }
}
