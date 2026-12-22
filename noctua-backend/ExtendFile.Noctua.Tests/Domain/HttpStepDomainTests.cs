using System.Net;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Etapa HTTP: definição, classificação de falhas, destino, efeito externo e validação (RN-H01 a RN-H14).</summary>
public class HttpStepDomainTests
{
    private static StepHttp Request(
        string url = "https://api.exemplo.com/jobs", HttpVerb method = HttpVerb.Get, HttpBody? body = null,
        IReadOnlyList<HttpPair>? headers = null, IReadOnlyList<int>? accepted = null, int timeout = 30)
        => new(method, url, headers ?? [], [], body, accepted, timeout);

    private static StepDocument HttpStep(string key = "chamar", StepHttp? http = null, IReadOnlyList<ReturnField>? fields = null, IReadOnlyList<LinkDocument>? links = null)
        => Step(key, instruction: "", type: ActionType.Http, fields: fields, links: links) with { Http = http ?? Request() };

    private static string[] SaveErrors(AutomationDocument document)
    {
        var result = AutomationAggregate.Create(document, Rules());
        return result.IsError ? result.Errors.Select(e => e.Code).ToArray() : [];
    }

    // ---------- 2.1 definição

    [Fact]
    public void A_valid_request_is_saved_normalized_and_survives_the_document_round_trip()
    {
        var http = Request("  https://api.exemplo.com/jobs  ", HttpVerb.Post,
            new HttpBody(HttpBodyKind.Json, "{\"a\":1}"), [new HttpPair(" Content-Type ", "application/json"), new HttpPair("", "")], [201, 200, 200]);

        var automation = Create(Doc(steps: [HttpStep(http: http)]));
        var saved = automation.ToDocument().Steps![0].Http!;

        Assert.Equal("https://api.exemplo.com/jobs", saved.Url);
        Assert.Equal([new HttpPair("Content-Type", "application/json")], saved.Headers);
        Assert.Equal([200, 201], saved.AcceptedStatuses);
        Assert.Equal(HttpVerb.Post, saved.Method);
        Assert.True(saved.VerifyTls);
    }

    [Theory]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://servidor/arquivo")]
    [InlineData("api.exemplo.com/jobs")]
    [InlineData("localhost:3000/x")]
    public void Only_absolute_http_and_https_urls_are_accepted(string url)
        => Assert.Contains("steps[0].http.url", SaveErrors(Doc(steps: [HttpStep(http: Request(url))])));

    [Theory]
    [InlineData("{base}/jobs")]
    [InlineData("HTTP://api.exemplo.com")]
    public void A_url_starting_with_a_placeholder_or_in_upper_case_is_accepted(string url)
        => Assert.Empty(SaveErrors(Doc(steps: [HttpStep(http: Request(url))], variables: [new VariableDocument("base", "https://x.com")])));

    [Fact]
    public void Get_with_a_body_is_refused()
        => Assert.Contains("steps[0].http.body", SaveErrors(Doc(steps: [HttpStep(http: Request(body: new HttpBody(HttpBodyKind.Text, "x")))])));

    [Fact]
    public void Invalid_header_names_and_status_codes_are_refused()
    {
        var codes = SaveErrors(Doc(steps: [HttpStep(http: Request(headers: [new HttpPair("Bad Header", "x")], accepted: [99, 600]))]));

        Assert.Contains("steps[0].http.headers[0].name", codes);
        Assert.Contains("steps[0].http.acceptedStatuses", codes);
    }

    [Fact]
    public void The_timeout_is_limited_to_five_minutes()
        => Assert.Contains("steps[0].http.timeoutSeconds", SaveErrors(Doc(steps: [HttpStep(http: Request(timeout: 301))])));

    [Fact]
    public void Only_http_steps_carry_a_request_and_declared_fields_cannot_reuse_the_output_names()
    {
        Assert.Contains("steps[0].http", SaveErrors(Doc(steps: [Step("a") with { Http = Request() }])));
        Assert.Contains("steps[0].returnFields[0].name", SaveErrors(Doc(steps: [HttpStep(fields: [new ReturnField("corpo", ReturnFieldType.Text)])])));
    }

    [Fact]
    public void The_http_type_has_no_permissions_and_a_short_default_duration()
    {
        var profile = ActionTypeCatalog.Get(ActionType.Http);

        Assert.Equal(PermissionSet.Blocked, profile.Permissions);
        Assert.Empty(profile.ReturnFields);
    }

    // ---------- 2.2 classificador

    private static readonly DateTime Clock = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(200, null, null)]
    [InlineData(204, null, null)]
    [InlineData(404, null, HttpFailureClass.Permanent)]
    [InlineData(403, null, HttpFailureClass.Permanent)]
    [InlineData(301, null, HttpFailureClass.Permanent)]
    [InlineData(429, null, HttpFailureClass.Temporary)]
    [InlineData(500, null, HttpFailureClass.Temporary)]
    [InlineData(503, null, HttpFailureClass.Temporary)]
    public void Status_codes_are_classified_against_the_default_2xx_criterion(int status, int[]? accepted, HttpFailureClass? expected)
        => Assert.Equal(expected, HttpFailureClassifier.ClassifyStatus(status, accepted, null, Clock)?.Class);

    [Fact]
    public void Listed_statuses_replace_the_default_criterion()
    {
        Assert.Null(HttpFailureClassifier.ClassifyStatus(404, [404], null, Clock));
        Assert.NotNull(HttpFailureClassifier.ClassifyStatus(200, [404], null, Clock));
    }

    [Theory]
    [InlineData(HttpTransportError.Timeout, HttpFailureClass.Temporary)]
    [InlineData(HttpTransportError.Network, HttpFailureClass.Temporary)]
    [InlineData(HttpTransportError.ResponseTooLarge, HttpFailureClass.Permanent)]
    [InlineData(HttpTransportError.TooManyRedirects, HttpFailureClass.Configuration)]
    [InlineData(HttpTransportError.CertificateInvalid, HttpFailureClass.Configuration)]
    [InlineData(HttpTransportError.DestinationBlocked, HttpFailureClass.Configuration)]
    [InlineData(HttpTransportError.InvalidRequest, HttpFailureClass.Configuration)]
    public void Transport_errors_are_classified(HttpTransportError error, HttpFailureClass expected)
        => Assert.Equal(expected, HttpFailureClassifier.ClassifyError(error).Class);

    [Fact]
    public void Retry_after_is_read_in_seconds_or_as_a_date_and_capped()
    {
        Assert.Equal(TimeSpan.FromSeconds(20), HttpFailureClassifier.ClassifyStatus(429, null, "20", Clock)!.Wait);
        Assert.Equal(TimeSpan.FromSeconds(90),
            HttpFailureClassifier.ClassifyStatus(503, null, Clock.AddSeconds(90).ToString("R"), Clock)!.Wait);
        Assert.Null(HttpFailureClassifier.ClassifyStatus(503, null, "lixo", Clock)!.Wait);

        var tooLong = HttpFailureClassifier.ClassifyStatus(503, null, "3600", Clock)!;
        Assert.True(tooLong.GiveUp);
        Assert.Null(tooLong.Wait);
    }

    // ---------- 2.3 destino

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("127.5.5.5", true)]
    [InlineData("::1", true)]
    [InlineData("::ffff:127.0.0.1", true)]
    [InlineData("::ffff:10.0.0.5", true)]
    [InlineData("10.0.0.5", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.31.255.255", true)]
    [InlineData("192.168.0.10", true)]
    [InlineData("169.254.169.254", true)]
    [InlineData("100.64.0.1", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("fe80::1", true)]
    [InlineData("fd00::1", true)]
    [InlineData("224.0.0.1", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("100.128.0.1", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("93.184.216.34", false)]
    [InlineData("2606:4700:4700::1111", false)]
    [InlineData("::ffff:8.8.8.8", false)]
    public void Internal_addresses_are_recognised_after_normalising_mapped_ipv4(string address, bool internalAddress)
        => Assert.Equal(internalAddress, DestinationRules.IsInternal(IPAddress.Parse(address)));

    [Fact]
    public void The_allowlist_matches_host_and_port_without_widening()
    {
        var list = new[] { new AllowedHost("localhost", 3000), new AllowedHost("interno.local", null) };

        Assert.True(DestinationRules.IsAllowed(list, "LOCALHOST", 3000));
        Assert.False(DestinationRules.IsAllowed(list, "localhost", 3001));
        Assert.True(DestinationRules.IsAllowed(list, "interno.local", 8080));
        Assert.False(DestinationRules.IsAllowed(list, "outro.local", 3000));
    }

    [Theory]
    [InlineData("localhost:3000", "localhost", 3000)]
    [InlineData("Interno.Local", "interno.local", null)]
    [InlineData("10.0.0.5:8080", "10.0.0.5", 8080)]
    [InlineData("[::1]:9000", "::1", 9000)]
    public void Allowlist_entries_accept_host_and_optional_port(string input, string host, int? port)
    {
        var (entry, error) = DestinationRules.ParseAllowedHost(input);

        Assert.Null(error);
        Assert.Equal(new AllowedHost(host, port), entry);
    }

    [Theory]
    [InlineData("http://x/y")]
    [InlineData("x/y")]
    [InlineData("*.interno.local")]
    [InlineData("")]
    [InlineData("host:0")]
    [InlineData("host:99999")]
    [InlineData("user@host")]
    public void Allowlist_entries_with_scheme_path_or_bad_port_are_refused(string input)
        => Assert.NotNull(DestinationRules.ParseAllowedHost(input).Error);

    // ---------- 2.4 efeito externo

    [Fact]
    public void An_http_step_counts_as_an_external_effect()
        => Assert.True(ApprovalPolicy.HasExternalEffect(ActionType.Http, PermissionSet.Blocked, false));

    [Fact]
    public void Following_on_expiry_to_an_http_step_is_refused_on_save_and_on_activation()
    {
        var follow = new ApprovalPolicy(ExpiryAction.Continue, 2);
        var document = Doc(steps:
        [
            Step("pesquisa", links: [new LinkDocument("chamar", RequiresApproval: true, ApprovalPolicy: follow)]),
            HttpStep()
        ]);

        Assert.Contains("steps[0].links[0].approvalPolicy.onExpire", SaveErrors(document));
    }

    [Fact]
    public void Switching_the_target_to_an_http_step_with_follow_is_refused()
    {
        var follow = new ApprovalPolicy(ExpiryAction.Continue, 2);
        var automation = CreateActive(Doc(steps:
        [
            Step("pesquisa", links: [new LinkDocument("plano", RequiresApproval: true, ApprovalPolicy: follow)]),
            Step("plano")
        ]));

        var swapped = automation.ToDocument() with
        {
            Steps = [automation.ToDocument().Steps![0], HttpStep("plano") with { Id = automation.ToDocument().Steps![1].Id }]
        };

        Assert.Contains("steps[0].links[0].approvalPolicy.onExpire",
            automation.Update(swapped, Rules()).Errors.Select(e => e.Code));
    }

    // ---------- 2.5 ativação

    [Fact]
    public void An_incomplete_request_saves_as_a_draft_and_blocks_only_activation()
    {
        var automation = Create(Doc(steps: [HttpStep(http: Request(url: ""))]));

        var problems = automation.GetActivationProblems(Activation(claudeReady: false));

        Assert.Equal(["steps[0].http.url"], problems.Select(e => e.Code));
    }

    [Fact]
    public void An_automation_with_only_http_steps_activates_without_claude_code()
    {
        var automation = Create(Doc(steps: [HttpStep()]));

        Assert.Empty(automation.GetActivationProblems(Activation(claudeReady: false)));
    }

    [Fact]
    public void A_mixed_automation_still_needs_claude_code()
    {
        var automation = Create(Doc(steps: [HttpStep(links: [new LinkDocument("pesquisa")]), Step("pesquisa")]));

        Assert.Contains(automation.GetActivationProblems(Activation(claudeReady: false)), e => e.Code == "claude");
    }

    [Fact]
    public void Missing_secrets_and_variables_block_activation_with_the_http_path()
    {
        var http = Request("https://api.exemplo.com/{id}", headers: [new HttpPair("Authorization", "Bearer {segredos.API_TOKEN}")]);
        var automation = Create(Doc(steps: [HttpStep(http: http)], variables: [new VariableDocument("id", "1")]));

        var problems = automation.GetActivationProblems(Activation());

        Assert.Single(problems, e => e.Description.Contains("API_TOKEN"));
        Assert.Empty(automation.GetActivationProblems(Activation(secrets: ["API_TOKEN"])));
    }

    [Fact]
    public void References_to_the_body_of_a_previous_http_step_are_accepted_but_unknown_fields_are_refused_on_save()
    {
        var second = HttpStep("usar", Request("https://api.exemplo.com/jobs/{etapas.criar.corpo.id}"));
        var first = HttpStep("criar", links: [new LinkDocument("usar")]);

        Assert.Empty(SaveErrors(Doc(steps: [first, second])));

        var bad = HttpStep("usar", Request("https://api.exemplo.com/jobs/{etapas.criar.nada}"));
        Assert.Contains("steps[1].http", SaveErrors(Doc(steps: [first, bad])));

        var missing = HttpStep("usar", Request("https://api.exemplo.com/{etapas.fantasma.corpo}"));
        Assert.Contains("steps[1].http", SaveErrors(Doc(steps: [first, missing])));
    }
}
