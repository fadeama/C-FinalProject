using System.Collections.Generic;

namespace Telhai.DotNet.PlayerProject
{
    /// <summary>
    /// Represents metadata information about a song that comes from an external API or is entered by the user.
    /// This class is separate from <see cref="MusicTrack"/> so that the UI and service layers can
    /// operate on richer data without polluting the basic library model.  It also includes a list of
    /// additional images that may be associated with the song via the editing window.
    /// </summary>
    public class SongMetadata
    {
        /// <summary>
        /// Gets or sets the full file system path of the audio file.  This value is used as the key
        /// when caching metadata on disk.
        /// </summary>
        public string FilePath { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the title of the song.  When metadata is retrieved from an external API
        /// this value may differ from the file name.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the artist associated with the song.  This may be empty if the API lookup
        /// fails or does not return an artist.
        /// </summary>
        public string Artist { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the album the song belongs to.  This may be empty if the API lookup fails
        /// or does not return an album.
        /// </summary>
        public string Album { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the URL of the album artwork.  The UI will load this image from the
        /// network if no additional images have been added via the edit window.
        /// </summary>
        public string AlbumArtUrl { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a collection of additional image paths associated with the song.  These
        /// images are stored locally and managed through the edit window.  When present they will
        /// be displayed in a loop during playback.  Paths should be absolute.
        /// </summary>
        public List<string> AdditionalImages { get; set; } = new List<string>();
    }
}