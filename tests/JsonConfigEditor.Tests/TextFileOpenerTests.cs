using JsonConfigEditor.Core;

namespace JsonConfigEditor.Tests;

public class TextFileOpenerTests
{
    [Theory]
    [InlineData(@"C:\x\appsettings.local.json")]
    [InlineData(@"C:\x\APPS.JSON")]
    [InlineData(@"C:\x\editor-20261227.log")]
    public void Text_oeffnet_im_Standardprogramm(string path)
    {
        var start = TextFileOpener.StartInfo(path);
        Assert.Equal(path, start.FileName);
        Assert.True(start.UseShellExecute);
    }

    [Theory]
    [InlineData(@"C:\x\user.cmd")]
    [InlineData(@"C:\x\user.BAT")]
    [InlineData(@"C:\x\user.js")]
    [InlineData(@"C:\x\user.ps1")]
    [InlineData(@"C:\x\user.lnk")]
    [InlineData(@"C:\x\user.json.cmd")]
    [InlineData(@"C:\x\user.json.")]
    [InlineData(@"C:\x\user")]
    public void Alles_andere_wird_nie_ausgefuehrt_sondern_im_Windows_Editor_gezeigt(string path)
    {
        var start = TextFileOpener.StartInfo(path);
        Assert.Equal(Path.Combine(Environment.SystemDirectory, "notepad.exe"), start.FileName, ignoreCase: true);
        Assert.Equal($"\"{path}\"", start.Arguments);
    }
}
