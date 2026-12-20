using System.IO.Compression;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;
using SkillSync.Application.Abstractions;

namespace SkillSync.Infrastructure.Documents;

/// <summary>
/// ATS-friendly CV generation (settled 2026-12-20): one column, standard
/// headings (Summary / Skills / Experience / Projects), real extractable
/// text, no tables, no images. PDF via QuestPDF; Word as a hand-built
/// .docx (Office Open XML) so it stays editable with no extra dependency.
/// </summary>
public sealed class CvGenerator : ICvGenerator
{
    static CvGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        // Embedded Arabic font: without it Arabic CV text neither renders
        // nor extracts on servers that lack an Arabic system font.
        var assembly = typeof(CvGenerator).Assembly;
        foreach (var name in assembly.GetManifestResourceNames()
                     .Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)))
        {
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is not null) FontManager.RegisterFont(stream);
        }
    }

    public byte[] GeneratePdf(CvData d)
    {
        var contact = ContactLine(d);
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(42);
                page.DefaultTextStyle(t => t.FontFamily("Noto Sans Arabic").FontSize(10.5f).LineHeight(1.45f));
                page.Content().Column(col =>
                {
                    col.Spacing(4);
                    col.Item().Text(d.DisplayName).FontSize(20).Bold();
                    if (!string.IsNullOrWhiteSpace(d.ProfessionalTitle))
                        col.Item().Text(d.ProfessionalTitle).FontSize(12);
                    col.Item().Text(contact).FontSize(10);
                    if (!string.IsNullOrWhiteSpace(d.Summary))
                    {
                        Heading(col, "Summary");
                        col.Item().Text(d.Summary);
                    }
                    if (d.Skills.Count > 0)
                    {
                        Heading(col, "Skills");
                        col.Item().Text(string.Join(", ", d.Skills));
                    }
                    if (d.Experiences.Count > 0)
                    {
                        Heading(col, "Experience");
                        foreach (var e in d.Experiences)
                        {
                            col.Item().PaddingTop(4).Text(t =>
                            {
                                t.Span($"{e.Title} - {e.Organization}").Bold();
                                t.Span($"  ({e.Period})");
                            });
                            if (!string.IsNullOrWhiteSpace(e.Location))
                                col.Item().Text(e.Location).FontSize(10);
                            if (!string.IsNullOrWhiteSpace(e.Description))
                                col.Item().Text(e.Description);
                        }
                    }
                    if (d.Works.Count > 0)
                    {
                        Heading(col, "Projects");
                        foreach (var w in d.Works)
                        {
                            col.Item().PaddingTop(4).Text(w.Title).Bold();
                            if (!string.IsNullOrWhiteSpace(w.Description))
                                col.Item().Text(w.Description);
                            if (!string.IsNullOrWhiteSpace(w.LinkUrl))
                                col.Item().Text(w.LinkUrl).FontSize(10);
                        }
                    }
                    if (d.RatingsCount > 0)
                    {
                        Heading(col, "Platform Record");
                        col.Item().Text(
                            $"SkillSync rating {d.AverageRating:0.0} from {d.RatingsCount} reviews, " +
                            $"{d.CompletedCount} completed services. Profile: /p/{d.PublicSlug}");
                    }
                });
            });
        }).GeneratePdf();
    }

    private static void Heading(ColumnDescriptor col, string text)
        => col.Item().PaddingTop(12).BorderBottom(0.7f).PaddingBottom(2)
            .Text(text.ToUpperInvariant()).FontSize(12).Bold();

    private static string ContactLine(CvData d)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(d.City)) parts.Add(d.City);
        if (!string.IsNullOrWhiteSpace(d.Email)) parts.Add(d.Email);
        if (!string.IsNullOrWhiteSpace(d.Phone)) parts.Add(d.Phone);
        parts.Add($"SkillSync: /p/{d.PublicSlug}");
        return string.Join(" | ", parts);
    }

    public byte[] GenerateDocx(CvData d)
    {
        var body = new StringBuilder();
        body.Append(Para(d.DisplayName, size: 40, bold: true));
        if (!string.IsNullOrWhiteSpace(d.ProfessionalTitle))
            body.Append(Para(d.ProfessionalTitle, size: 24));
        body.Append(Para(ContactLine(d), size: 20));
        if (!string.IsNullOrWhiteSpace(d.Summary))
        {
            body.Append(HeadingPara("Summary"));
            body.Append(Para(d.Summary));
        }
        if (d.Skills.Count > 0)
        {
            body.Append(HeadingPara("Skills"));
            body.Append(Para(string.Join(", ", d.Skills)));
        }
        if (d.Experiences.Count > 0)
        {
            body.Append(HeadingPara("Experience"));
            foreach (var e in d.Experiences)
            {
                body.Append(Para($"{e.Title} - {e.Organization} ({e.Period})", bold: true));
                if (!string.IsNullOrWhiteSpace(e.Location)) body.Append(Para(e.Location, size: 20));
                if (!string.IsNullOrWhiteSpace(e.Description)) body.Append(Para(e.Description));
            }
        }
        if (d.Works.Count > 0)
        {
            body.Append(HeadingPara("Projects"));
            foreach (var w in d.Works)
            {
                body.Append(Para(w.Title, bold: true));
                if (!string.IsNullOrWhiteSpace(w.Description)) body.Append(Para(w.Description));
                if (!string.IsNullOrWhiteSpace(w.LinkUrl)) body.Append(Para(w.LinkUrl, size: 20));
            }
        }
        if (d.RatingsCount > 0)
        {
            body.Append(HeadingPara("Platform Record"));
            body.Append(Para(
                $"SkillSync rating {d.AverageRating:0.0} from {d.RatingsCount} reviews, " +
                $"{d.CompletedCount} completed services. Profile: /p/{d.PublicSlug}"));
        }

        var documentXml =
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""" +
            """<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">""" +
            $"<w:body>{body}" +
            """<w:sectPr><w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="850" w:right="850" w:bottom="850" w:left="850"/></w:sectPr>""" +
            "</w:body></w:document>";
        const string contentTypes =
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""" +
            """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">""" +
            """<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>""" +
            """<Default Extension="xml" ContentType="application/xml"/>""" +
            """<Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>""" +
            "</Types>";
        const string rels =
            """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""" +
            """<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">""" +
            """<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>""" +
            "</Relationships>";

        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(zip, "[Content_Types].xml", contentTypes);
            AddEntry(zip, "_rels/.rels", rels);
            AddEntry(zip, "word/document.xml", documentXml);
        }
        return stream.ToArray();
    }

    private static void AddEntry(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private static string HeadingPara(string text)
        => $"""<w:p><w:pPr><w:spacing w:before="240" w:after="80"/><w:pBdr><w:bottom w:val="single" w:sz="6" w:space="2" w:color="173F35"/></w:pBdr></w:pPr><w:r><w:rPr><w:b/><w:sz w:val="24"/></w:rPr><w:t xml:space="preserve">{Escape(text.ToUpperInvariant())}</w:t></w:r></w:p>""";

    private static string Para(string text, int size = 21, bool bold = false)
        => $"""<w:p><w:pPr><w:spacing w:after="60"/></w:pPr><w:r><w:rPr>{(bold ? "<w:b/>" : "")}<w:sz w:val="{size}"/></w:rPr><w:t xml:space="preserve">{Escape(text)}</w:t></w:r></w:p>""";

    private static string Escape(string text) => text
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;");
}
