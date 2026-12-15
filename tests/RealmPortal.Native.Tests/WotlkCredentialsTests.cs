using System.Text;
using System.Security.Cryptography;
using RealmPortal.Contracts;
using RealmPortal.Native;
using Xunit;
namespace RealmPortal.Native.Tests;

public sealed class WotlkCredentialsTests
{
    [Fact]
    public void SrpVerifierMatchesIndependentLittleEndianReference()
    {
        var salt=Convert.FromHexString("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f");
        var verifier=WotlkCredentials.Verifier("TESTACCOUNT","TestPass123!",salt);
        Assert.Equal("a544e2b09e2467ef1be8e67f1c1d6b90b32bfc3159264a4f8084dd5922f80a59",Convert.ToHexString(verifier).ToLowerInvariant());
        Assert.True(WotlkCredentials.Verify("testaccount","tESTpASS123!",salt,verifier));
        Assert.False(WotlkCredentials.Verify("OTHERACCOUNT","TestPass123!",salt,verifier));
        Assert.False(WotlkCredentials.Verify("TESTACCOUNT","WrongPass123!",salt,verifier));
        salt[0]^=1;Assert.False(WotlkCredentials.Verify("TESTACCOUNT","TestPass123!",salt,verifier));
    }
    [Fact]
    public void SrpVerifierRetainsAll32BytesWhenHighByteIsZero()
    {
        var salt=Convert.FromHexString("6700000000000000000000000000000000000000000000000000000000000000");
        var verifier=WotlkCredentials.Verifier("PADDING","Padding123!",salt);
        Assert.Equal(32,verifier.Length);Assert.Equal("6d8ac134db63eaf8ce043fb442a1f799db219a0970d0f8138752a937b5016000",Convert.ToHexString(verifier).ToLowerInvariant());
    }
    [Fact]
    public void MalformedSrpMaterialCannotAuthenticate()
    {
        Assert.Throws<ArgumentException>(()=>WotlkCredentials.Verifier("ACCOUNT","password",new byte[31]));
        Assert.False(WotlkCredentials.Verify("ACCOUNT","password",new byte[32],new byte[31]));
        Assert.False(WotlkCredentials.Verify("ACCOUNT","password",new byte[33],new byte[32]));
    }
    [Fact]
    public void AccountAndPasswordRulesHonorCoreBoundaries()
    {
        Assert.Equal("ACCOUNT_1",WotlkCredentials.AccountName("account_1"));
        Assert.Equal(new string('A',17),WotlkCredentials.AccountName(new string('a',17)));
        foreach(var name in new[]{"",new string('a',18),"bad name","ékezet","' OR 1=1","account\n"})Assert.Throws<DemoException>(()=>WotlkCredentials.AccountName(name));
        WotlkCredentials.ValidatePassword("a");WotlkCredentials.ValidatePassword(new string('p',16));WotlkCredentials.ValidatePassword("12345678",true);
        foreach(var password in new[]{"",new string('p',17),"unicodeé","line\nbreak"})Assert.Throws<DemoException>(()=>WotlkCredentials.ValidatePassword(password));
        Assert.Throws<DemoException>(()=>WotlkCredentials.ValidatePassword("1234567",true));
    }
    [Fact]
    public void EncryptedTotpSecretUsesNativeIvAnd12ByteTagLayout()
    {
        var packet=Convert.FromHexString("0388dace60b6a392f328c2b971b2fe78"+"000000000000000000000000"+"ab6e47d42cec13bdf53a67b2");
        Assert.Equal(new byte[16],WotlkCredentials.TotpSecret(packet,"0"));
        // Independent Python cryptography AESGCM vector: nonzero key catches
        // the core BigNumber-to-little-endian key conversion as well as GCM.
        var nonzero=Convert.FromHexString("d7b41daa04495b357a1616c0d74e9101a112e4970102030405060708090a0b0c426e0923159783f9a3830e5b");
        Assert.Equal(Encoding.ASCII.GetBytes("12345678901234567890"),WotlkCredentials.TotpSecret(nonzero,"ffeeddccbbaa99887766554433221100"));
        packet[0]^=1;Assert.ThrowsAny<CryptographicException>(()=>WotlkCredentials.TotpSecret(packet,"0"));
        Assert.Throws<CryptographicException>(()=>WotlkCredentials.TotpSecret(new byte[24],"0"));
        Assert.Equal(new byte[]{1,2,3},WotlkCredentials.TotpSecret(new byte[]{1,2,3},""));
    }
    [Fact]
    public void TotpMatchesRfcReferenceAndOnlyAdjacentTimeWindows()
    {
        var secret=Encoding.ASCII.GetBytes("12345678901234567890");
        var now=DateTimeOffset.FromUnixTimeSeconds(59);
        Assert.True(WotlkCredentials.VerifyTotp(secret,"287082",now));
        Assert.True(WotlkCredentials.VerifyTotp(secret,"287082",now.AddSeconds(30)));
        Assert.False(WotlkCredentials.VerifyTotp(secret,"287082",now.AddSeconds(90)));
        Assert.True(WotlkCredentials.VerifyTotp(secret,"081804",DateTimeOffset.FromUnixTimeSeconds(1111111109)));
        foreach(var code in new[]{"","12345","1234567","abcdef","000000"})Assert.False(WotlkCredentials.VerifyTotp(secret,code,now));
        Assert.False(WotlkCredentials.VerifyTotp([],"287082",now));
    }
}
