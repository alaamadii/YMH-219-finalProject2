using ProjectBrain.Application.Folders;
using ProjectBrain.Application.Prompts;
using Xunit;

namespace ProjectBrain.Tests;

public class ContinuityTests
{
    [Fact]
    public void EmailNotificationsDistinguishSettingsFromDelivery()
    {
        const string task = "إشعارات البريد الإلكتروني";
        var scan = new FolderAnalysis("", "", [], [],
            [new(task, "PROJECT_DOCUMENTATION.md:492"), new("أنشئ حساب بريدك الإلكتروني", "GITHUB_SETUP.md:7")], []);
        var content = CodexTaskPrompt.Generate("ScholerShips", PromptType.Feature, task, "", scan, [], null,
            [new("PROJECT_DOCUMENTATION.md", 469, 500, "doc", "Support", "pip install\n" + task, 1),
             new("admin/settings/page.tsx", 209, 240, "code", "Name", "<Bell />\nvalue: emailNotifications", 1),
             new("portal/settings/page.tsx", 235, 266, "code", "Name", "إعدادات الإشعارات", 1),
             new("portal/settings/page.tsx", 131, 162, "code", "Name", "البريد الإلكتروني disabled", 1)]).Content;
        Assert.DoesNotContain("GITHUB_SETUP", content, StringComparison.Ordinal);
        Assert.DoesNotContain("pip install", content, StringComparison.Ordinal);
        Assert.DoesNotContain("disabled", content, StringComparison.Ordinal);
        Assert.Contains("emailNotifications", content, StringComparison.Ordinal);
        Assert.Contains("portal/settings/page.tsx:235", content, StringComparison.Ordinal);
        Assert.Contains("PROJECT_DOCUMENTATION.md:492", content, StringComparison.Ordinal);
        Assert.Contains("opt-out", content, StringComparison.Ordinal);
    }

    [Fact]
    public void ArabicBugUsesRetrievedSymbolToFindEnglishDecisionAndTest()
    {
        var draft = CodexTaskPrompt.Generate("Shop", PromptType.BugFix, "الخصم بيتكرر مرتين", "", null,
            [new("Decision", "ApplyDiscount", "Only the service applies discounts")], null,
            [new("Checkout.cs", 4, 7, "code", "ApplyDiscount", "ApplyDiscount(cart);", 1),
             new("CheckoutTests.cs", 8, 10, "code", "DiscountOnce", "Assert.Equal(90, total);", 2)]);
        Assert.Contains("Only the service applies discounts", draft.Content, StringComparison.Ordinal);
        Assert.Contains("Regression target: CheckoutTests.cs:8-10", draft.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void HandoffKeepsSessionTailAndRedactsSecrets()
    {
        var scan = new FolderAnalysis("", "Build", [], [], [new("Verify cart", "Cart.cs:3")], []);
        var text = SessionHandoff.Build("Shop", "Build", scan, [],
            [new("Session", "Chat", new string('a', 900) + "\nNext: test checkout\nsk-12345678901234567890")]);
        Assert.Contains("Next: test checkout", text, StringComparison.Ordinal);
        Assert.Contains("Cart.cs:3", text, StringComparison.Ordinal);
        Assert.DoesNotContain("12345678901234567890", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TaskUsesDescriptionAndLateConversationEvidence()
    {
        var scan = new FolderAnalysis("", "Build", ["src/Invoice.cs"],
            [new("Paint toolbar", "style.md:1")], [], [])
        {
            BlockedItems = [new("Invoice rounding fails", "issues.md:4")]
        };
        var draft = CodexTaskPrompt.Generate("Shop", PromptType.BugFix, "Fix totals", "", scan,
            [new("Memory", "Conversation / work", new string('x', 900) + "\nInvoice failed for zero tax")],
            "Invoice calculation");
        Assert.Contains("Invoice failed for zero tax", draft.Content, StringComparison.Ordinal);
        Assert.Contains("src/Invoice.cs", draft.Content, StringComparison.Ordinal);
        Assert.Contains("issues.md:4", draft.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("Paint toolbar", draft.Content, StringComparison.Ordinal);
    }
}
