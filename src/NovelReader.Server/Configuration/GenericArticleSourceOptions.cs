namespace NovelReader.Server.Configuration;

public sealed class GenericArticleSourceOptions
{
    public const string SectionName = "GenericArticleSource";

    public List<GenericArticleSiteOptions> Sites { get; set; } = [];
}

public sealed class GenericArticleSiteOptions
{
    public string Host { get; set; } = "";
    public string TitleSelector { get; set; } = "";
    public string ChapterListSelector { get; set; } = "";
    public string ContentSelector { get; set; } = "";
    public string PermissionNote { get; set; } = "";
}
