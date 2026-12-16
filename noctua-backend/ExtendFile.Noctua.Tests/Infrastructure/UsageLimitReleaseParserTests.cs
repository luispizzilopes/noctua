using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

namespace ExtendFile.Noctua.Tests.Infrastructure;

public class UsageLimitReleaseParserTests
{
    // 2026-12-16 01:00 UTC (01:00 do FakeClock padrão); em São Paulo (UTC-3, sem horário de verão) ainda é 15/12 às 22:00.
    private static readonly DateTime Now = new(2026, 12, 16, 1, 0, 0, DateTimeKind.Utc);

    private static DateTime Utc(int year, int month, int day, int hour, int minute = 0)
        => new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    private static TimeZoneInfo Zone(string id) => TimeZoneInfo.FindSystemTimeZoneById(id);

    private static DateTime? Parse(string? text, DateTime? now = null, TimeZoneInfo? zone = null)
        => UsageLimitReleaseParser.TryParse(text, now ?? Now, zone ?? TimeZoneInfo.Utc, out var release) ? release : null;

    // ---------- epoch (forma exata)

    [Fact]
    public void An_epoch_after_the_pipe_is_the_exact_release_time()
    {
        var expected = Utc(2026, 12, 16, 15);
        var epoch = new DateTimeOffset(expected).ToUnixTimeSeconds();

        var release = Parse($"Claude AI usage limit reached|{epoch}");

        Assert.Equal(expected, release);
        Assert.Equal(DateTimeKind.Utc, release!.Value.Kind);
    }

    [Theory]
    [InlineData(4102444800)]   // ano 2100: não é uma liberação
    [InlineData(1700000000)]   // novembro de 2023: já passou
    public void An_epoch_that_does_not_look_like_a_release_is_ignored(long epoch)
    {
        Assert.Null(Parse($"Claude AI usage limit reached|{epoch}"));
    }

    // ---------- hora local ("resets 3pm")

    [Theory]
    [InlineData("5-hour limit reached ∙ resets 3pm", 15, 0)]
    [InlineData("You've hit your limit · resets 3pm", 15, 0)]
    [InlineData("limit reached, resets at 15:00", 15, 0)]
    [InlineData("limit reached, resets 15:30", 15, 30)]
    [InlineData("limit reached, resets 3:30 pm", 15, 30)]
    [InlineData("limit reached, resets 9am", 9, 0)]
    [InlineData("limit reached, resets 12pm", 12, 0)]
    [InlineData("LIMIT REACHED, RESETS 3PM", 15, 0)]
    public void Local_times_resolve_to_the_next_occurrence_today_when_still_ahead(string text, int hour, int minute)
    {
        Assert.Equal(Utc(2026, 12, 16, hour, minute), Parse(text));
    }

    [Fact]
    public void A_time_that_already_passed_today_means_tomorrow()
    {
        var sixteenHundred = Utc(2026, 12, 16, 16);

        Assert.Equal(Utc(2026, 12, 17, 15), Parse("resets 3pm", sixteenHundred));
    }

    [Fact]
    public void The_exact_current_minute_counts_as_passed_and_means_tomorrow()
    {
        Assert.Equal(Utc(2026, 12, 17, 15), Parse("resets 3pm", Utc(2026, 12, 16, 15)));
    }

    [Fact]
    public void Midnight_is_12am_and_wraps_to_the_next_day()
    {
        Assert.Equal(Utc(2026, 12, 17, 0), Parse("resets 12am"));
    }

    [Fact]
    public void The_zone_written_in_the_message_wins_over_the_instance_zone()
    {
        // 01:00 UTC é 22:00 de 15/12 em São Paulo; "3pm" em São Paulo é o dia 16 às 15:00 locais = 18:00 UTC.
        Assert.Equal(Utc(2026, 12, 16, 18), Parse("resets 3pm (America/Sao_Paulo)", zone: TimeZoneInfo.Utc));
    }

    [Fact]
    public void Without_a_zone_in_the_message_the_instance_zone_is_used()
    {
        Assert.Equal(Utc(2026, 12, 16, 18), Parse("resets 3pm", zone: Zone("America/Sao_Paulo")));
    }

    [Fact]
    public void An_unknown_zone_in_the_message_falls_back_to_the_instance_zone()
    {
        Assert.Equal(Utc(2026, 12, 16, 18), Parse("resets 3pm (Fuso/Inexistente)", zone: Zone("America/Sao_Paulo")));
    }

    [Theory]
    [InlineData("resets 3pm (UTC)")]
    [InlineData("resets 3pm (GMT)")]
    public void Utc_and_gmt_are_understood(string text)
    {
        Assert.Equal(Utc(2026, 12, 16, 15), Parse(text, zone: Zone("America/Sao_Paulo")));
    }

    // ---------- com data

    [Theory]
    [InlineData("resets Dec 17, 3pm", 2026, 12, 17, 15)]
    [InlineData("resets December 20 at 9am", 2026, 12, 20, 9)]
    [InlineData("resets Dec 17 · 3pm", 2026, 12, 17, 15)]
    [InlineData("resets Dec 17th, 3pm", 2026, 12, 17, 15)]
    public void A_date_in_the_message_pins_the_day(string text, int year, int month, int day, int hour)
    {
        Assert.Equal(Utc(year, month, day, hour), Parse(text));
    }

    [Fact]
    public void A_date_that_already_went_by_this_year_means_next_year()
    {
        Assert.Equal(Utc(2027, 1, 3, 9), Parse("resets Jan 3, 9am"));
    }

    // ---------- horário de verão

    [Fact]
    public void A_local_time_that_does_not_exist_on_the_spring_forward_day_moves_to_the_first_valid_instant()
    {
        // 08/03/2026, Nova York pula de 02:00 para 03:00: 02:30 não existe e vira 03:30 EDT (UTC-4) = 07:30 UTC.
        var release = Parse("resets 2:30am (America/New_York)", Utc(2026, 3, 7, 20));

        Assert.Equal(Utc(2026, 3, 8, 7, 30), release);
    }

    // ---------- o que não é confiável

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("limit reached")]
    [InlineData("nada de horário aqui")]
    [InlineData("resets 3")]             // sem am/pm nem minutos é ambíguo demais
    [InlineData("resets 13pm")]
    [InlineData("resets 0am")]
    [InlineData("resets 25:00")]
    [InlineData("resets 9:75am")]
    public void Texts_without_a_trustworthy_time_give_nothing(string? text)
    {
        Assert.Null(Parse(text));
    }
}
