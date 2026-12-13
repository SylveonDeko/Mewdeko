using System.Text.Json.Nodes;
using DataModel;
using Mewdeko.Modules.Permissions.Common;
using Mewdeko.Modules.Utility.Services;
using Mewdeko.Modules.Utility.Services.Impl;
using NUnit.Framework;

namespace Mewdeko.Tests;

[TestFixture]
public class AiSupportToolTests
{
    private static ClaudeTurn Play(params string[] events)
    {
        var turn = new ClaudeTurn();
        foreach (var data in events)
            turn.Read(data);
        return turn;
    }

    [Test]
    public void TurnCollectsTextAcrossDeltas()
    {
        var turn = new ClaudeTurn();
        turn.Read("""{"type":"message_start","message":{"usage":{"input_tokens":12,"output_tokens":1}}}""");
        turn.Read("""{"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}""");
        var first = turn.Read(
            """{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"Hello "}}""");
        var second = turn.Read(
            """{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"there"}}""");
        turn.Read("""{"type":"content_block_stop","index":0}""");
        turn.Read(
            """{"type":"message_delta","delta":{"stop_reason":"end_turn"},"usage":{"output_tokens":7}}""");
        turn.Read("""{"type":"message_stop"}""");

        Assert.Multiple(() =>
        {
            Assert.That(first.Text, Is.EqualTo("Hello "));
            Assert.That(second.Text, Is.EqualTo("there"));
            Assert.That(turn.StopReason, Is.EqualTo("end_turn"));
            Assert.That(turn.InputTokens, Is.EqualTo(12));
            Assert.That(turn.OutputTokens, Is.EqualTo(7));
            Assert.That(turn.Finished, Is.True);
            Assert.That((string?)turn.ToAssistantMessage()["content"]![0]!["text"], Is.EqualTo("Hello there"));
        });
    }

    [Test]
    public void TurnRebuildsToolCallInput()
    {
        var turn = new ClaudeTurn();
        var started = turn.Read(
            """{"type":"content_block_start","index":0,"content_block":{"type":"tool_use","id":"toolu_1","name":"search_messages","input":{}}}""");
        turn.Read(
            """{"type":"content_block_delta","index":0,"delta":{"type":"input_json_delta","partial_json":"{\"query\": \"ref"}}""");
        turn.Read(
            """{"type":"content_block_delta","index":0,"delta":{"type":"input_json_delta","partial_json":"und policy\"}"}}""");
        turn.Read("""{"type":"content_block_stop","index":0}""");
        turn.Read("""{"type":"message_delta","delta":{"stop_reason":"tool_use"},"usage":{"output_tokens":20}}""");

        var call = turn.ToolCalls.Single();
        Assert.Multiple(() =>
        {
            Assert.That(started.ToolStarted, Is.True);
            Assert.That(call.Id, Is.EqualTo("toolu_1"));
            Assert.That(call.Name, Is.EqualTo("search_messages"));
            Assert.That(AiSupportToolService.Describe(call), Is.EqualTo("refund policy"));
            Assert.That(turn.ServerToolCalls, Is.Empty);
            Assert.That((string?)turn.ToAssistantMessage()["content"]![0]!["input"]!["query"],
                Is.EqualTo("refund policy"));
        });
    }

    [Test]
    public void TurnKeepsServerToolBlocksAndDropsEmptyText()
    {
        var turn = Play(
            """{"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}""",
            """{"type":"content_block_stop","index":0}""",
            """{"type":"content_block_start","index":1,"content_block":{"type":"server_tool_use","id":"srvtoolu_1","name":"web_search","input":{}}}""",
            """{"type":"content_block_delta","index":1,"delta":{"type":"input_json_delta","partial_json":"{\"query\":\"mewdeko\"}"}}""",
            """{"type":"content_block_stop","index":1}""",
            """{"type":"content_block_start","index":2,"content_block":{"type":"web_search_tool_result","tool_use_id":"srvtoolu_1","content":[{"type":"web_search_result","url":"https://example.com","title":"Example","encrypted_content":"abc"}]}}""",
            """{"type":"content_block_stop","index":2}""",
            """{"type":"content_block_start","index":3,"content_block":{"type":"text","text":""}}""",
            """{"type":"content_block_delta","index":3,"delta":{"type":"citations_delta","citation":{"type":"web_search_result_location","url":"https://example.com"}}}""",
            """{"type":"content_block_delta","index":3,"delta":{"type":"text_delta","text":"Found it."}}""",
            """{"type":"content_block_stop","index":3}""");

        var content = turn.ToAssistantMessage()["content"]!.AsArray();
        Assert.Multiple(() =>
        {
            Assert.That(content.Select(block => (string?)block!["type"]),
                Is.EqualTo(new[] { "server_tool_use", "web_search_tool_result", "text" }));
            Assert.That(turn.ServerToolCalls.Single().Name, Is.EqualTo("web_search"));
            Assert.That(turn.ToolCalls, Is.Empty);
            Assert.That(content[2]!["citations"]!.AsArray(), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void TurnKeepsThinkingSignature()
    {
        var turn = Play(
            """{"type":"content_block_start","index":0,"content_block":{"type":"thinking","thinking":"","signature":""}}""",
            """{"type":"content_block_delta","index":0,"delta":{"type":"signature_delta","signature":"sig"}}""",
            """{"type":"content_block_stop","index":0}""");

        var block = turn.ToAssistantMessage()["content"]![0]!;
        Assert.That((string?)block["signature"], Is.EqualTo("sig"));
    }

    [Test]
    public void TurnThrowsOnStreamError()
    {
        var turn = new ClaudeTurn();
        Assert.That(
            () => turn.Read("""{"type":"error","error":{"type":"overloaded_error","message":"Overloaded"}}"""),
            Throws.InvalidOperationException.With.Message.EqualTo("Overloaded"));
    }

    [Test]
    public void ToolResultMessagePairsEachCall()
    {
        var message = ClaudeClient.ToolResultMessage([("a", "one", false), ("b", "two", true)]);
        var content = message["content"]!.AsArray();

        Assert.Multiple(() =>
        {
            Assert.That((string?)message["role"], Is.EqualTo("user"));
            Assert.That((string?)content[0]!["tool_use_id"], Is.EqualTo("a"));
            Assert.That((bool)content[1]!["is_error"]!, Is.True);
        });
    }

    [TestCase("docs.example.com", "docs.example.com")]
    [TestCase("https://www.Example.com/wiki/Home", "example.com")]
    [TestCase("  http://wiki.example.org:8080/x ", "wiki.example.org")]
    [TestCase("localhost", null)]
    [TestCase("http://127.0.0.1/admin", null)]
    [TestCase("", null)]
    public void SitesAreReducedToHostNames(string input, string? expected)
    {
        Assert.That(AiSupportToolService.NormalizeSite(input), Is.EqualTo(expected));
    }

    [TestCase("example.com", true)]
    [TestCase("docs.example.com", true)]
    [TestCase("DOCS.EXAMPLE.COM", true)]
    [TestCase("notexample.com", false)]
    [TestCase("example.com.evil.net", false)]
    public void OnlyListedSitesAndTheirSubdomainsAreAllowed(string host, bool expected)
    {
        Assert.That(AiSupportToolService.IsAllowedHost(host, ["example.com"]), Is.EqualTo(expected));
    }

    [Test]
    public void StoredListsIgnoreBlanksAndRepeats()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AiSupportToolService.ParseChannelIds("5, 7,,x,5"), Is.EqualTo(new ulong[] { 5, 7 }));
            Assert.That(AiSupportToolService.ParseSites("a.com\n\nb.com\na.com"),
                Is.EqualTo(new[] { "a.com", "b.com" }));
            Assert.That(AiSupportToolService.ParseChannelIds(null), Is.Empty);
        });
    }

    [Test]
    public void PageTextSkipsChromeAndListsSameSiteLinks()
    {
        const string html = """
                            <html><head><title>Setup &amp; Install</title><script>var hidden = 1;</script></head>
                            <body>
                              <nav><a href="/guide/start">Getting started</a><a href="https://other.net/x">Elsewhere</a></nav>
                              <main><h1>Install</h1><p>Run the <b>installer</b> first.</p><p>Then restart.</p>
                              <a href="faq#top">FAQ</a></main>
                              <footer>Footer words</footer>
                            </body></html>
                            """;

        var result = JsonNode.Parse(AiSupportToolService.DescribePage(html,
            new Uri("https://docs.example.com/guide/install"), ["example.com"]))!;
        var text = (string?)result["text"];
        var links = result["links"]!.AsArray().Select(link => (string?)link!["url"]).ToList();

        Assert.Multiple(() =>
        {
            Assert.That((string?)result["title"], Is.EqualTo("Setup & Install"));
            Assert.That(text, Does.Contain("Run the installer first."));
            Assert.That(text, Does.Contain("Then restart."));
            Assert.That(text, Does.Not.Contain("hidden"));
            Assert.That(text, Does.Not.Contain("Footer words"));
            Assert.That(text, Does.Not.Contain("Getting started"));
            Assert.That((bool)result["truncated"]!, Is.False);
            Assert.That(links, Is.EqualTo(new[]
            {
                "https://docs.example.com/guide/start", "https://docs.example.com/guide/faq"
            }));
        });
    }

    [Test]
    public void ToolListFollowsTheSettings()
    {
        var service = new AiSupportToolService(null!, null!);
        var bare = service.BuildTools(new GuildAiConfig(), true);
        var full = service.BuildTools(new GuildAiConfig
        {
            WebSearchEnabled = true, SearchChannelIds = "5", KnowledgeSites = "docs.example.com"
        }, true);
        var stranger = service.BuildTools(new GuildAiConfig
        {
            WebSearchEnabled = true, SearchChannelIds = "5"
        }, false);

        Assert.Multiple(() =>
        {
            Assert.That(Names(bare), Is.EqualTo(new[] { "get_user_info", "search_members" }));
            Assert.That(Names(full), Is.EqualTo(new[]
            {
                "web_search", "get_user_info", "search_members", "search_messages", "read_page"
            }));
            Assert.That(Names(stranger), Is.EqualTo(new[] { "web_search" }));
            Assert.That((string?)full[4]!["description"], Does.Contain("https://docs.example.com/"));
        });
    }

    [Test]
    public void BlockToolIsOfferedOnlyWhenAllowed()
    {
        var service = new AiSupportToolService(null!, null!);
        var allowed = service.BuildTools(new GuildAiConfig(), true, true);
        var notAllowed = service.BuildTools(new GuildAiConfig(), true);
        var rule = new Permission1
        {
            PrimaryTarget = (int)PrimaryPermissionType.User,
            SecondaryTarget = (int)SecondaryPermissionType.Command,
            SecondaryTargetName = "AIChat"
        };
        var moduleRule = new Permission1
        {
            SecondaryTarget = (int)SecondaryPermissionType.Module, SecondaryTargetName = "aichat"
        };

        Assert.Multiple(() =>
        {
            Assert.That(Names(allowed), Does.Contain("block_member").And.Contain("warn_member"));
            Assert.That(Names(notAllowed), Does.Not.Contain("block_member").And.Not.Contain("warn_member"));
            Assert.That(AiBlockService.DescribeWarnings([]), Does.Contain("no recorded warnings"));
            Assert.That(AiBlockService.DescribeWarnings(["asked for pi twice"]),
                Does.Contain("1 recorded warning(s)").And.Contain("- asked for pi twice"));
            Assert.That(AiBlockService.IsAiRule(rule), Is.True);
            Assert.That(AiBlockService.IsAiRule(moduleRule), Is.False);
        });
    }

    [Test]
    public void HtmlLinksBecomeDiscordLinks()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AiSupportToolService.FixLinks("""See <a href="https://github.com/ggml-org/llama.cpp/">llama.cpp</a>."""),
                Is.EqualTo("See [llama.cpp](https://github.com/ggml-org/llama.cpp/)."));
            Assert.That(AiSupportToolService.FixLinks("""<a href="general">r0da asked in #general</a> about it"""),
                Is.EqualTo("r0da asked in #general about it"));
            Assert.That(AiSupportToolService.FixLinks("Already [fine](https://example.com)"),
                Is.EqualTo("Already [fine](https://example.com)"));
        });
    }

    private static AiMessage Stored(int id, string role, string content = "text")
    {
        return new AiMessage
        {
            Id = id, Role = role, Content = content
        };
    }

    [Test]
    public void HistoryEndsWithTheNewestMemberMessage()
    {
        var history = AiHistory.Recent([
            Stored(1, "system"), Stored(2, "user"), Stored(3, "assistant"), Stored(9, "user"), Stored(4, "user"),
            Stored(5, "assistant")
        ], 5);

        Assert.That(history.Select(m => m.Id), Is.EqualTo(new[] { 2, 3, 4, 5, 9 }));
    }

    [Test]
    public void QuestionUsesForwardedTextWhenNothingIsTyped()
    {
        Assert.That(AiHistory.Question("", ["I can't write"]), Is.EqualTo("Forwarded message:\nI can't write"));
        Assert.That(AiHistory.Question(" why? ", [" this ", null, " "]),
            Is.EqualTo("why?\n\nForwarded message:\nthis"));
        Assert.That(AiHistory.Question(null, [null, ""]), Is.Empty);
        Assert.That(AiHistory.Question("", [], 2), Is.EqualTo("Attached images: 2"));
    }

    [Test]
    public void ImagesJoinTheNewestRequestMessage()
    {
        var urls = AiHistory.ImageUrls([
            ("image/png", "https://cdn.example/a.png"), ("text/plain", "https://cdn.example/b.txt"),
            ("IMAGE/JPEG; q=1", "https://cdn.example/c.jpg"), (null, "https://cdn.example/d"), ("image/webp", " ")
        ]);
        var messages = ClaudeClient.ToRequestMessages([Stored(1, "user"), Stored(2, "assistant"), Stored(3, "user")]);

        ClaudeClient.AttachImages(messages, urls);

        Assert.That(urls, Is.EqualTo(new[] { "https://cdn.example/a.png", "https://cdn.example/c.jpg" }));
        Assert.That(messages[1]!["content"], Is.InstanceOf<JsonValue>());
        var content = messages[2]!["content"]!.AsArray();
        Assert.That(content.Select(block => (string?)block!["type"]), Is.EqualTo(new[] { "image", "image", "text" }));
        Assert.That((string?)content[0]!["source"]!["url"], Is.EqualTo("https://cdn.example/a.png"));
    }

    [Test]
    public void HistoryStartsAtAMemberMessageAndSkipsBlanks()
    {
        var history = AiHistory.Recent([
            Stored(1, "user"), Stored(2, "assistant"), Stored(3, "user"), Stored(4, "assistant", " "),
            Stored(5, "user"), Stored(6, "assistant"), Stored(7, "user")
        ], 4);

        Assert.That(history.Select(m => m.Id), Is.EqualTo(new[] { 3, 5, 6, 7 }));
    }

    [Test]
    public void SystemPromptNamesTheAskingMember()
    {
        var withPrompt = AiSupportToolService.WithAsker("Help with Linux.", "techflash", 42);
        var alone = AiSupportToolService.WithAsker(" ", "techflash", 42);

        Assert.That(withPrompt, Does.StartWith("Help with Linux.\n\nThe member asking is techflash (ID 42)."));
        Assert.That(alone, Does.StartWith("The member asking is techflash (ID 42)."));
    }

    private static IEnumerable<string?> Names(JsonArray tools)
    {
        return tools.Select(tool => (string?)tool!["name"]);
    }
}
