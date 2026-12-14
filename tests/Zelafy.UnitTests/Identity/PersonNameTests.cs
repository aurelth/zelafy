using Zelafy.Identity.Domain;
using Zelafy.SharedKernel.Results;

namespace Zelafy.UnitTests.Identity;

public class PersonNameTests
{
    [Theory]
    [InlineData("Maria Souza", "Maria Souza")]
    [InlineData("José", "José")]
    [InlineData("João Pedro D'Ávila", "João Pedro D'Ávila")]
    [InlineData("Ana Clara O’Neil", "Ana Clara O’Neil")]
    [InlineData("Ana-Clara Müller-Çelik", "Ana-Clara Müller-Çelik")]
    [InlineData("Dr. Ana Lima", "Dr. Ana Lima")]
    [InlineData("Jo", "Jo")]
    [InlineData("李雷", "李雷")]
    [InlineData("राम कुमार", "राम कुमार")]
    [InlineData("Ax\u0301a", "Ax\u0301a")]
    [InlineData("maria souza", "maria souza")]
    public void ANormalName_IsAcceptedAsItIs(string input, string expected)
    {
        var result = PersonName.Create(input);

        result.IsSuccess.Should().BeTrue();
        result.Value.Value.Should().Be(expected, "o nome não ganha maiúsculas nem perde acento: é como a pessoa escreveu");
    }

    [Theory]
    [InlineData("  Maria   da   Silva  ", "Maria da Silva")]
    [InlineData("Maria\tda\nSilva", "Maria da Silva")]
    [InlineData("Maria Souza", "Maria Souza")]
    [InlineData(" Maria Souza ", "Maria Souza")]
    public void Whitespace_IsCollapsedAndTrimmed(string input, string expected)
    {
        PersonName.Create(input).Value.Value.Should().Be(expected);
    }

    [Fact]
    public void AnAccentWrittenInTwoWays_IsTheSameName()
    {
        var composed = PersonName.Create("José").Value;
        var decomposed = PersonName.Create("José").Value;

        decomposed.Value.Should().Be("José");
        decomposed.Should().Be(composed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    [InlineData("A")]
    [InlineData("A.")]
    [InlineData(" . - ' ")]
    [InlineData("123")]
    [InlineData("Ana1")]
    [InlineData("Ana 2")]
    [InlineData("Ana_Lima")]
    [InlineData("Ana@Lima")]
    [InlineData("<b>Ana</b>")]
    [InlineData("Ana,Lima")]
    [InlineData("Ana😀")]
    public void ATextThatIsNotAName_IsRefused(string? input)
    {
        var result = PersonName.Create(input);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.InvalidName);
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Theory]
    [InlineData("Ana\0Lima")]
    [InlineData("Ana\u0007Lima")]
    [InlineData("Ana​Lima")]
    [InlineData("Ana‍Lima")]
    [InlineData("Ana‮Lima")]
    [InlineData("﻿Ana Lima")]
    public void InvisibleAndControlCharacters_AreRefused(string input)
    {
        PersonName.Create(input).Error.Should().Be(IdentityErrors.InvalidName);
    }

    [Theory]
    [InlineData("\uD800Ana")]
    [InlineData("Ana\uDC00")]
    public void TextThatIsNotValidUnicode_IsRefusedWithoutThrowing(string input)
    {
        PersonName.Create(input).Error.Should().Be(IdentityErrors.InvalidName);
    }

    [Fact]
    public void TheLimitIs80Characters_AfterTheTextIsNormalized()
    {
        PersonName.Create(new string('a', PersonName.MaxLength)).IsSuccess.Should().BeTrue();
        PersonName.Create(new string('a', PersonName.MaxLength + 1)).IsFailure.Should().BeTrue();

        // Cento e sessenta caracteres escritos com acento separado são 80 depois de normalizados: cabem.
        PersonName.Create(string.Concat(Enumerable.Repeat("é", PersonName.MaxLength))).IsSuccess.Should().BeTrue();
        PersonName.Create(string.Concat(Enumerable.Repeat("é", PersonName.MaxLength + 1))).IsFailure.Should().BeTrue();

        // Espaços a mais não contam: 40 letras separadas por uma pilha de espaços valem 80 caracteres no máximo.
        PersonName.Create(new string('a', 40) + new string(' ', 200) + new string('b', 39)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void TwoLettersAreEnough_AndOneLetterIsNot()
    {
        PersonName.MinLetters.Should().Be(2);
        PersonName.Create("Al").IsSuccess.Should().BeTrue();
        PersonName.Create("A-").IsFailure.Should().BeTrue();
        PersonName.Create("A l").IsSuccess.Should().BeTrue("duas letras separadas por espaço são duas letras");
    }
}
