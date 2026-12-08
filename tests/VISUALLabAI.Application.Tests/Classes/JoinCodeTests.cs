using VISUALLabAI.Application.Classes;

namespace VISUALLabAI.Application.Tests.Classes;

public class JoinCodeTests
{
    [Fact]
    public void Generated_codes_use_only_unambiguous_characters()
    {
        for (var i = 0; i < 500; i++)
        {
            var code = JoinCode.Generate();
            Assert.Equal(JoinCode.Length, code.Length);
            Assert.All(code, ch => Assert.Contains(ch, JoinCode.Alphabet));
        }
        Assert.DoesNotContain('0', JoinCode.Alphabet);
        Assert.DoesNotContain('O', JoinCode.Alphabet);
        Assert.DoesNotContain('1', JoinCode.Alphabet);
        Assert.DoesNotContain('I', JoinCode.Alphabet);
        Assert.DoesNotContain('L', JoinCode.Alphabet);
    }

    [Fact]
    public void Generated_codes_vary() =>
        Assert.True(Enumerable.Range(0, 50).Select(_ => JoinCode.Generate()).Distinct().Count() > 45);

    [Theory]
    [InlineData("K7M-Q2P", "K7MQ2P")]
    [InlineData("k7m q2p", "K7MQ2P")]
    [InlineData(" K7MQ2P ", "K7MQ2P")]
    public void Normalize_accepts_what_students_type(string input, string expected) =>
        Assert.Equal(expected, JoinCode.Normalize(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("K7M-Q2")]      // too short
    [InlineData("K7M-Q2PX")]    // too long
    [InlineData("K0M-Q2P")]     // 0 is not in the alphabet
    [InlineData("K7M_Q2P")]
    public void Normalize_rejects_malformed_codes(string? input) =>
        Assert.Null(JoinCode.Normalize(input));

    [Fact]
    public void Format_inserts_a_dash() => Assert.Equal("K7M-Q2P", JoinCode.Format("K7MQ2P"));
}
