using RealmPortal.Contracts;
using Xunit;
namespace RealmPortal.Native.Tests;
public sealed class WelcomeSettingsTests
{
 [Fact]public void WelcomeMessageUsesSelectedLanguageThenEnglishThenHungarian()
 {
  var settings=new WelcomeSettings(Messages:new(){{"hu","Szia"},{"en","Hello"},{"de","Hallo"}});
  Assert.Equal("Hallo",WelcomeRules.Message(settings,"de"));Assert.Equal("Hello",WelcomeRules.Message(settings,"ru"));settings.Messages!.Remove("en");Assert.Equal("Szia",WelcomeRules.Message(settings,"ru"));settings.Messages.Clear();Assert.Equal("",WelcomeRules.Message(settings,"hu"));
 }
 [Theory][InlineData("wow.example.com")][InlineData("127.0.0.1")][InlineData("::1")][InlineData("")]
 public void WelcomeAcceptsExplicitGameHostAndPlainText(string host)
 {WelcomeRules.Validate(new(Messages:new(){{"hu","Hello\n<em>plain text</em>"}},RealmListHost:host));}
 [Theory][InlineData("https://wow.example.com")][InlineData("wow.example.com/path")][InlineData("wow.example.com\nset realmlist attacker")][InlineData("wow example.com")][InlineData("wow.example.com:3724")]
 public void WelcomeRejectsUrlsCommandsAndInvalidHostnames(string host)=>Assert.Throws<DemoException>(()=>WelcomeRules.Validate(new(RealmListHost:host)));
 [Fact]public void WelcomeBoundsVersionMessageAndLocaleKeys()
 {
  WelcomeRules.Validate(new(ClientVersion:new('x',60),Messages:new(){{"pt-BR",new('x',4000)}}));
  Assert.Throws<DemoException>(()=>WelcomeRules.Validate(new(ClientVersion:new('x',61))));Assert.Throws<DemoException>(()=>WelcomeRules.Validate(new(Messages:new(){{"en",new('x',4001)}})));Assert.Throws<DemoException>(()=>WelcomeRules.Validate(new(Messages:new(){{"../en","Hello"}})));Assert.Throws<DemoException>(()=>WelcomeRules.Validate(new(Messages:new(){{"en","Hello\0"}})));
 }
}
