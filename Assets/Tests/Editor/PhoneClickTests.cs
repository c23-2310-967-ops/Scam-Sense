using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

/// <summary>
/// The handheld phone's screen is a world-space canvas built in code. Without a GraphicRaycaster and an event
/// camera the EventSystem never sends it clicks, so the underlined details of a text message on the phone
/// could not be inspected (found in Level 1, question E02). PocketPhone.Build only runs in Play mode
/// (it uses Destroy), so this checks the code that builds the canvas.
/// </summary>
public class PhoneClickTests
{
    static string Code => File.ReadAllText("Assets/Scripts/Game/PocketPhone.cs");

    [Test]
    public void PhoneScreenCanvas_HasGraphicRaycaster()
    {
        StringAssert.IsMatch(@"new GameObject\(""Screen"",[^;]*GraphicRaycaster", Code,
            "The phone's Screen canvas needs a GraphicRaycaster, or clicks on its underlined details are ignored");
    }

    [Test]
    public void PhoneScreenCanvas_HasEventCamera()
    {
        Assert.IsTrue(Regex.IsMatch(Code, @"canvas\.worldCamera\s*=\s*cam\s*;"),
            "The phone's world-space canvas needs its event camera, so the clicked link is found at the right place");
    }
}
