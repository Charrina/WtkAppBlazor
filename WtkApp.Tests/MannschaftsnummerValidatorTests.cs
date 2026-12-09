using WtkApp.Models;
using WtkApp.Services;

namespace WtkApp.Tests;

public sealed class MannschaftsnummerValidatorTests
{
    [Fact]
    public void Validate_CountsParticipantsPerCompetitionAndClub()
    {
        var wettkampf = new Wettkampf
        {
            Wettkampfnummer = "A1",
            TeamStärkeMax = 2
        };
        var teilnehmer = new[]
        {
            Participant("1", "A1", "V1", 1),
            Participant("2", "A1", "V1", 1),
            Participant("3", "A1", "V2", 1)
        };

        var result = MannschaftsnummerValidator.Validate(
            teilnehmer,
            [wettkampf],
            Participant("4", "A1", "V1", 1));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_AllowsMaximumTeamStrength()
    {
        var wettkampf = new Wettkampf
        {
            Wettkampfnummer = "A1",
            TeamStärkeMax = 2
        };
        var teilnehmer = new[]
        {
            Participant("1", "A1", "V1", 1),
            Participant("2", "A1", "V1", 1)
        };

        var result = MannschaftsnummerValidator.Validate(
            teilnehmer,
            [wettkampf],
            Participant("1", "A1", "V1", 1));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_IgnoresAKParticipants()
    {
        var wettkampf = new Wettkampf
        {
            Wettkampfnummer = "A1",
            TeamStärkeMax = 1
        };
        var teilnehmer = new[]
        {
            new Teilnehmer
            {
                PersonID = "1",
                Wettkampfnummer = "A1",
                Vereinsnummer = "V1",
                Teamnummer = 1,
                IstAK = true
            }
        };

        var result = MannschaftsnummerValidator.Validate(
            teilnehmer,
            [wettkampf],
            Participant("2", "A1", "V1", 1));

        Assert.True(result.IsValid);
    }

    private static Teilnehmer Participant(string personId, string wettkampfnummer, string vereinsnummer, int teamnummer)
    {
        return new Teilnehmer
        {
            PersonID = personId,
            Wettkampfnummer = wettkampfnummer,
            Vereinsnummer = vereinsnummer,
            Teamnummer = teamnummer
        };
    }
}
