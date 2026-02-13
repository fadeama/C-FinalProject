using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Telhai.DotNet.PlayerProject
{
    /// <summary>
    /// Provides asynchronous access to song metadata from the iTunes Search API and manages a
    /// persistent cache of results on disk.  This service encapsulates all network and file I/O,
    /// allowing the UI to remain responsive by using async/await.  Callers should cancel any
    /// outstanding requests via the returned <see cref="CancellationToken"/> when changing
    /// tracks to avoid wasted work.
    /// </summary>
    public class MetadataService
    {
        private const string CacheFileName = "metadata_cache.json";

        private readonly Dictionary<string, SongMetadata> _cache;
        private readonly HttpClient _httpClient;

        public MetadataService()
        {
            _cache = new Dictionary<string, SongMetadata>(StringComparer.OrdinalIgnoreCase);
            _httpClient = new HttpClient();
            LoadCache();
        }

        /// <summary>
        /// Attempts to load the metadata cache from disk.  Errors are silently ignored to avoid
        /// interrupting the application on corrupted or missing files.
        /// </summary>
        private void LoadCache()
        {
            try
            {
                if (File.Exists(CacheFileName))
                {
                    var json = File.ReadAllText(CacheFileName);
                    var list = JsonSerializer.Deserialize<List<SongMetadata>>(json);
                    if (list != null)
                    {
                        foreach (var item in list)
                        {
                            if (!string.IsNullOrEmpty(item.FilePath) && !_cache.ContainsKey(item.FilePath))
                            {
                                _cache[item.FilePath] = item;
                            }
                        }
                    }
                }
            }
            catch
            {
                // swallow exceptions to keep the app functional if the cache cannot be read
            }
        }

        /// <summary>
        /// Persists the current metadata cache to disk.  Errors are swallowed quietly; failure to
        /// write the cache should not crash the application.
        /// </summary>
        private void SaveCache()
        {
            try
            {
                var list = _cache.Values.ToList();
                var options = new JsonSerializerOptions { WriteIndented = true };
                var json = JsonSerializer.Serialize(list, options);
                File.WriteAllText(CacheFileName, json);
            }
            catch
            {
                // ignore write failures
            }
        }

        /// <summary>
        /// Gets cached metadata for the given file path if available.  Returns null when no
        /// metadata has been stored yet.
        /// </summary>
        public SongMetadata? GetCachedMetadata(string filePath)
        {
            _cache.TryGetValue(filePath, out var result);
            return result;
        }

        /// <summary>
        /// Retrieves metadata for the provided track.  If a cached entry exists it is returned
        /// immediately.  Otherwise a request is made to the iTunes Search API and the results
        /// parsed into a <see cref="SongMetadata"/> instance.  On network or parse errors a
        /// minimal metadata instance (file path and title) is returned and cached.
        /// </summary>
        public async Task<SongMetadata> GetMetadataAsync(MusicTrack track, CancellationToken token)
        {
            // Attempt to return cached metadata first
            if (_cache.TryGetValue(track.FilePath, out var cached))
            {
                return cached;
            }

            // Construct a search term from the file's title, replacing hyphens with spaces to
            // improve match accuracy.  The iTunes API expects spaces rather than hyphens.
            string searchTerm = track.Title.Replace("-", " ");
            string encoded = Uri.EscapeDataString(searchTerm);
            string url = $"https://itunes.apple.com/search?term={encoded}&entity=song&limit=1";

            try
            {
                using var response = await _httpClient.GetAsync(url, token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);

                string title = track.Title;
                string artist = string.Empty;
                string album = string.Empty;
                string artUrl = string.Empty;

                if (doc.RootElement.TryGetProperty("results", out var results) && results.GetArrayLength() > 0)
                {
                    var item = results[0];
                    if (item.TryGetProperty("trackName", out var jTitle))
                    {
                        title = jTitle.GetString() ?? title;
                    }
                    if (item.TryGetProperty("artistName", out var jArtist))
                    {
                        artist = jArtist.GetString() ?? string.Empty;
                    }
                    if (item.TryGetProperty("collectionName", out var jAlbum))
                    {
                        album = jAlbum.GetString() ?? string.Empty;
                    }
                    if (item.TryGetProperty("artworkUrl100", out var jArt))
                    {
                        artUrl = jArt.GetString() ?? string.Empty;
                        // Request a larger image by replacing the size in the URL if present
                        artUrl = artUrl.Replace("100x100", "600x600");
                    }
                }

                var metadata = new SongMetadata
                {
                    FilePath = track.FilePath,
                    Title = title,
                    Artist = artist,
                    Album = album,
                    AlbumArtUrl = artUrl,
                    AdditionalImages = new List<string>()
                };

                _cache[track.FilePath] = metadata;
                SaveCache();
                return metadata;
            }
            catch (Exception)
            {
                // On failure, return a minimal metadata record.  It still gets cached so
                // subsequent calls do not repeatedly hit the network for a failing song.
                var metadata = new SongMetadata
                {
                    FilePath = track.FilePath,
                    Title = track.Title,
                    Artist = string.Empty,
                    Album = string.Empty,
                    AlbumArtUrl = string.Empty,
                    AdditionalImages = new List<string>()
                };
                _cache[track.FilePath] = metadata;
                SaveCache();
                return metadata;
            }
        }

        /// <summary>
        /// Persists a modified metadata record back into the cache and writes it to disk.
        /// </summary>
        public void UpdateMetadata(SongMetadata metadata)
        {
            if (metadata == null || string.IsNullOrEmpty(metadata.FilePath))
                return;

            _cache[metadata.FilePath] = metadata;
            SaveCache();
        }
    }
}