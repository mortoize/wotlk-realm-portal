using RealmPortal.Native;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class NativeDbcTests
{
    [Fact]
    public void MissingAchievementDataRemainsUnavailable()
    { var dbc=new NativeDbc("");Assert.False(dbc.HasAchievements);Assert.Empty(dbc.AchievementPoints); }

    [Fact]
    public void AchievementPointsComeFromTheirActualWdbcField()
    {
        WithFile(writer=>{writer.Write(0x43424457u);writer.Write(1u);writer.Write(62u);writer.Write(248u);writer.Write(1u);for(var i=0;i<62;i++)writer.Write(i==0?123u:i==39?25u:0u);writer.Write((byte)0);},path=>
        {var dbc=new NativeDbc(path);Assert.True(dbc.HasAchievements);Assert.Equal(25u,dbc.AchievementPoints[123]);Assert.Single(dbc.AchievementPoints);});
    }
    [Fact]
    public void InvalidAchievementFormatIsRejectedInsteadOfInventingPoints()
    {
        WithFile(writer=>{writer.Write(0x43424457u);writer.Write(1u);writer.Write(62u);writer.Write(248u);writer.Write(1u);},path=>Assert.Throws<InvalidDataException>(()=>new NativeDbc(path)));
        WithFile(writer=>{writer.Write(0u);},path=>Assert.Throws<InvalidDataException>(()=>new NativeDbc(path)));
    }
    private static void WithFile(Action<BinaryWriter> write,Action<string> verify)
    {
        var root=Path.Combine(Path.GetTempPath(),"realmportal-dbc-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{using(var file=File.Create(Path.Combine(root,"Achievement.dbc")))using(var writer=new BinaryWriter(file))write(writer);verify(root);}
        finally{var parent=Directory.GetParent(Path.GetFullPath(root))!.FullName;if(!string.Equals(parent,Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar),OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))throw new InvalidOperationException("Unsafe temporary test directory.");Directory.Delete(root,true);}
    }
}
