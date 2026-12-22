using ProjectBrain.Application.Prompts;
using Xunit;

namespace ProjectBrain.Tests;

public sealed class ConversationMemoryTests
{
    [Fact]
    public void RoutesConversationActionToBugDraft()
    {
        var action = Assert.Single(ConversationMemory.NextActions("Done: cart\nNext: fix duplicated discount"));
        Assert.Equal(PromptType.BugFix, CodexTaskPrompt.InferType(action));
    }

    [Fact]
    public void ExtractsReportedFactsAndFlagsConflicts()
    {
        var result = ConversationMemory.Summarize("خلصنا تسجيل الدخول، وقررنا نستخدم JWT، بس لسا مشكلة التوكن موجودة، وبكرا بدنا نكملها.\nDone: checkout\nBlocked: checkout\nNot completed: migration");
        Assert.Contains("Reported done: خلصنا", result, StringComparison.Ordinal);
        Assert.Contains("Decision: وقررنا", result, StringComparison.Ordinal);
        Assert.Contains("Blocker: بس لسا", result, StringComparison.Ordinal);
        Assert.Contains("Next: وبكرا", result, StringComparison.Ordinal);
        Assert.Contains("Possible conflict", result, StringComparison.Ordinal);
        Assert.DoesNotContain("Reported done: Not completed", result, StringComparison.Ordinal);
    }

    [Fact]
    public void ImportsOnlyCurrentConversationBranch()
    {
        const string json = """
            [{"current_node":"b","mapping":{
              "a":{"parent":null,"message":{"author":{"role":"user"},"content":{"parts":["hello"]}}},
              "b":{"parent":"a","message":{"author":{"role":"assistant"},"content":{"parts":["world"]}}},
              "c":{"parent":"a","message":{"author":{"role":"assistant"},"content":{"parts":["unused"]}}}
            }}]
            """;
        Assert.Equal($"user: hello{Environment.NewLine}assistant: world", ConversationMemory.Import(json));
        Assert.Equal("hello", ConversationMemory.Import("hello"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[{},{}]")]
    [InlineData("{bad")]
    [InlineData("""{"current_node":"a","mapping":{"a":{"parent":"a"}}}""")]
    public void RejectsUnknownOrInvalidExport(string input) =>
        Assert.Throws<InvalidDataException>(() => ConversationMemory.Import(input));
}
