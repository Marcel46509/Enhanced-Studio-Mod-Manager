using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace RobloxStudioModManager.Classes.Globals
{
    public class GithubRelease
    {
        public class Item
        {
            [JsonProperty("id")]
            public long Id { get; set; }

            [JsonProperty("tag_name")]
            public string TagName { get; set; }

            [JsonProperty("name")]
            public string Name { get; set; }

            [JsonProperty("created_at")]
            public DateTime CreatedAt { get; set; }

            [JsonProperty("updated_at")]
            public DateTime UpdatedAt { get; set; }

            [JsonProperty("published_at")]
            public DateTime? PublishedAt { get; set; }

            [JsonProperty("author")]
            public Author Author { get; set; }

            [JsonProperty("assets")]
            public List<Asset> Assets { get; set; } = new();
        }

        public class Author
        {
            [JsonProperty("login")]
            public string Login { get; set; }

            [JsonProperty("html_url")]
            public string HtmlUrl { get; set; }

            [JsonProperty("type")]
            public string Type { get; set; }
        }

        public class Asset
        {
            [JsonProperty("id")]
            public long Id { get; set; }

            [JsonProperty("name")]
            public string Name { get; set; }

            [JsonProperty("content_type")]
            public string ContentType { get; set; }

            [JsonProperty("size")]
            public long Size { get; set; }

            [JsonProperty("browser_download_url")]
            public string BrowserDownloadUrl { get; set; }

            [JsonProperty("state")]
            public string State { get; set; }
        }
    }
}
