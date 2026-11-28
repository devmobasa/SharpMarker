using System.Xml.Linq;
using Markdig;

namespace SharpMarker.TestSupport;

/// <summary>Uses the default CommonMark pipeline and exposes rendered structure for small, focused assertions.</summary>
public static class CommonMarkChecks
{
    public static XElement Parse( string markdown ) => XElement.Parse( "<body>" + Markdown.ToHtml( markdown ) + "</body>", LoadOptions.PreserveWhitespace );
}
