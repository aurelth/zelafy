using Zelafy.Identity.Domain;

namespace Zelafy.UnitTests.Identity;

public class PersonNameShortNameTests
{
    [Theory]
    [InlineData("Carlos Dias", "Carlos D.")]
    [InlineData("Carlos de Souza", "Carlos S.")]
    [InlineData("Maria da Silva Santos", "Maria S.")]
    [InlineData("ana clara lima", "ana L.")]
    [InlineData("João Pedro D'Ávila", "João D.")]
    [InlineData("Ana-Clara Müller-Çelik", "Ana-Clara M.")]
    [InlineData("Luiz Álvares", "Luiz Á.")]
    [InlineData("Dr. Ana Lima", "Dr. L.")]
    public void TheShortName_IsTheFirstNameAndTheInitialOfTheLastOne(string name, string expected)
    {
        PersonName.Create(name).Value.ShortName().Should().Be(expected);
    }

    [Theory]
    [InlineData("José", "José")]
    [InlineData("Jo", "Jo")]
    public void ANameWithOneWord_StaysAsItIs(string name, string expected)
    {
        PersonName.Create(name).Value.ShortName().Should().Be(expected);
    }

    [Fact]
    public void ALastWordWithoutLetters_IsSkippedAndTheInitialComesFromTheWordBeforeIt()
    {
        PersonName.Create("Ana Silva .").Value.ShortName().Should().Be("Ana S.");
    }

    [Fact]
    public void WhenNoOtherWordHasALetter_OnlyTheFirstWordRemains()
    {
        PersonName.Create("Ana . -").Value.ShortName().Should().Be("Ana");
    }

    [Fact]
    public void AnInitialWithALooseAccent_KeepsTheAccentWithTheLetter()
    {
        // "x" com acento agudo não tem forma composta: a inicial é o par (letra e marca), não só a letra.
        var name = PersonName.Create("Ana X\u0301ia").Value;

        name.ShortName().Should().Be("Ana X\u0301.");
    }

    [Fact]
    public void TheShortName_NeverGrowsTheName_AndNeverLeaksTheMiddleOnes()
    {
        var name = PersonName.Create("Maria Aparecida Fernanda Souza").Value;

        name.ShortName().Should().Be("Maria S.").And.NotContain("Aparecida").And.NotContain("Fernanda");
    }
}
