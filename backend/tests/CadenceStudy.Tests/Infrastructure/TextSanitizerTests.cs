using CadenceStudy.Api.Infrastructure.Security;

namespace CadenceStudy.Tests.Infrastructure;

public class TextSanitizerTests
{
    [Fact]
    public void SanitizePlainText_StripsScriptsHtmlAndControlChars()
    {
        var dirty = "<script>alert('xss')</script><b>Hello</b>\0 World<style>body{}</style>!";
        var clean = TextSanitizer.SanitizePlainText(dirty, 100);
        Assert.Equal("Hello World!", clean);
    }

    [Fact]
    public void SanitizeSingleLine_CollapsesWhitespaceAndTruncates()
    {
        var dirty = "  <p>SQL\n   Joins\t\tBasics</p>  ";
        Assert.Equal("SQL Joins Basics", TextSanitizer.SanitizeSingleLine(dirty, 100));
        Assert.Equal("SQL Joins", TextSanitizer.SanitizeSingleLine(dirty, 9));
    }
}
