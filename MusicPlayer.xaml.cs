using Microsoft.Win32;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;

namespace Telhai.DotNet.PlayerProject
{
    /// <summary>
    /// Interaction logic for MusicPlayer.xaml
    /// </summary>
    public partial class MusicPlayer : Window
    {
        private MediaPlayer mediaPlayer = new MediaPlayer();
        private DispatcherTimer timer = new DispatcherTimer();
        private List<MusicTrack> library = new List<MusicTrack>();
        private bool isDragging = false;
        private const string FILE_NAME = "library.json";

        // Service that fetches and caches song metadata from an external API
        private readonly MetadataService metadataService = new MetadataService();
        // Token source used to cancel outstanding metadata requests when switching songs
        private CancellationTokenSource? metadataCts;
        // Timer used to rotate through associated images during playback
        private readonly DispatcherTimer imageTimer = new DispatcherTimer();
        private int imageIndex = 0;
        private List<string> currentImages = new List<string>();

        public MusicPlayer()
        {
            //--init all Hardcoded xaml into Elements Tree
            InitializeComponent();

            timer.Interval = TimeSpan.FromMilliseconds(500);
            timer.Tick += new EventHandler(Timer_Tick);

            // configure image rotation timer for album art and additional pictures
            imageTimer.Interval = TimeSpan.FromSeconds(3);
            imageTimer.Tick += ImageTimer_Tick;

            this.Loaded += MusicPlayer_Loaded;
            // this.MouseDoubleClick += MusicPlayer_MouseDoubleClick;
            // this.MouseDoubleClick += new MouseButtonEventHandler(MusicPlayer_MouseDoubleClick);
        }

        private void MusicPlayer_Loaded(object sender, RoutedEventArgs e)
        {
            this.LoadLibrary();
        }


        private void Timer_Tick(object? sender, EventArgs e)
        {
            // Update slider ONLY if music is loaded AND user is NOT holding the handle
            if (mediaPlayer.Source != null && mediaPlayer.NaturalDuration.HasTimeSpan && !isDragging)
            {
                sliderProgress.Maximum = mediaPlayer.NaturalDuration.TimeSpan.TotalSeconds;
                sliderProgress.Value = mediaPlayer.Position.TotalSeconds;
            }
        }

        // --- EMPTY PLACEHOLDERS TO MAKE IT BUILD ---
        private void BtnPlay_Click(object sender, RoutedEventArgs e)
        {
            // If a song is selected in the library list start playing it and load metadata.
            // Otherwise resume playback of the current song.
            if (lstLibrary.SelectedItem is MusicTrack selected)
            {
                PlayTrack(selected);
            }
            else
            {
                mediaPlayer.Play();
                timer.Start();
                txtStatus.Text = "Playing";
            }
        }
        private void BtnPause_Click(object sender, RoutedEventArgs e)
        {
            mediaPlayer.Pause();
            txtStatus.Text = "Paused";
        }
        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            mediaPlayer.Stop();
            timer.Stop();
            sliderProgress.Value = 0;
            txtStatus.Text = "Stopped";
            imageTimer.Stop();
        }

        private void SliderVolume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            mediaPlayer.Volume = sliderVolume.Value;
        }

        private void Slider_DragStarted(object sender, MouseButtonEventArgs e)
        {
            isDragging = true; // Stop timer updates
        }

        private void Slider_DragCompleted(object sender, MouseButtonEventArgs e)
        {
            isDragging = false; // Resume timer updates
            mediaPlayer.Position = TimeSpan.FromSeconds(sliderProgress.Value);
        }


        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            //File Dialog to choose file from system
            OpenFileDialog ofd = new OpenFileDialog();
            ofd.Multiselect = true;
            ofd.Filter = "MP3 Files|*.mp3";

            //User Confirmed
            if (ofd.ShowDialog() == true)
            {
                //iterate all files selected as tring
                foreach (string file in ofd.FileNames)
                {
                    //Create Object for each filr
                    MusicTrack track = new MusicTrack
                    {
                        //Only file name
                        Title = System.IO.Path.GetFileNameWithoutExtension(file),
                        //full path
                        FilePath = file
                    };
                    library.Add(track);
                }
                UpdateLibraryUI();
                SaveLibrary();
            }
        }

        private void UpdateLibraryUI()
        {
            //Take All library list as Source to the listbox
            //diaplay tostring for inner object whithin list
            lstLibrary.ItemsSource = null;
            lstLibrary.ItemsSource = library;
        }

        private void SaveLibrary()
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(library, options);
            File.WriteAllText(FILE_NAME, json);
        }

        private void LoadLibrary()
        {
            if (File.Exists(FILE_NAME))
            {
                //read File
                string json = File.ReadAllText(FILE_NAME);
                //Create List Of MusicTrack from json
                library = JsonSerializer.Deserialize<List<MusicTrack>>(json) ?? new List<MusicTrack>();
                //Show All loaded MusicTrack in List Box
                UpdateLibraryUI();
            }
        }

        private void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if (lstLibrary.SelectedItem is MusicTrack track)
            {
                library.Remove(track);
                UpdateLibraryUI();
                SaveLibrary();
            }
        }

        private void LstLibrary_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (lstLibrary.SelectedItem is MusicTrack track)
            {
                PlayTrack(track);
            }
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            //1) Create Settings Window Instance
            Settings settingsWin = new Settings();

            //2) Subscribe/register to OnScanCompleted Event
            settingsWin.OnScanCompleted += SettingsWin_OnScanCompleted;

            settingsWin.ShowDialog();

        }

        private void SettingsWin_OnScanCompleted(List<MusicTrack> newTracksEventData)
        {
            foreach (var track in newTracksEventData)
            {
                // Prevent duplicates based on FilePath
                if (!library.Any(x => x.FilePath == track.FilePath))
                {
                    library.Add(track);
                }
            }

            UpdateLibraryUI();
            SaveLibrary();
        }

        #region Metadata and Image Helpers

        /// <summary>
        /// Called periodically to advance to the next image in the current song's image collection.
        /// </summary>
        private void ImageTimer_Tick(object? sender, EventArgs e)
        {
            if (currentImages.Count == 0)
            {
                return;
            }
            imageIndex = (imageIndex + 1) % currentImages.Count;
            string source = currentImages[imageIndex];
            SetCoverImage(source);
        }

        /// <summary>
        /// Updates the cover image control with the specified URI.  If an error occurs while
        /// loading the image the default placeholder artwork is displayed instead.
        /// </summary>
        private void SetCoverImage(string source)
        {
            try
            {
                BitmapImage bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(source, UriKind.Absolute);
                bitmap.EndInit();
                imgCover.Source = bitmap;
            }
            catch
            {
                try
                {
                    string placeholder = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "default_cover.png");
                    BitmapImage def = new BitmapImage();
                    def.BeginInit();
                    def.CacheOption = BitmapCacheOption.OnLoad;
                    def.UriSource = new Uri(placeholder, UriKind.Absolute);
                    def.EndInit();
                    imgCover.Source = def;
                }
                catch
                {
                    // Ignore any further errors
                }
            }
        }

        /// <summary>
        /// Plays the specified track, updates the UI and begins fetching metadata asynchronously.
        /// </summary>
        /// <param name="track">The track to play.</param>
        private void PlayTrack(MusicTrack track)
        {
            // open and play audio
            mediaPlayer.Open(new Uri(track.FilePath));
            mediaPlayer.Play();
            timer.Start();

            // update status text
            txtStatus.Text = "Playing";

            // populate UI with basic info until metadata arrives
            lblSongTitle.Text = track.Title;
            lblArtist.Text = string.Empty;
            lblAlbum.Text = string.Empty;
            lblFilePath.Text = track.FilePath;

            // show placeholder image immediately
            SetCoverImage(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "default_cover.png"));

            // cancel any outstanding metadata request and start a new one
            metadataCts?.Cancel();
            metadataCts = new CancellationTokenSource();
            var ct = metadataCts.Token;
            _ = LoadMetadataAsync(track, ct);
        }

        /// <summary>
        /// Asynchronously retrieves metadata for the given track and updates the UI when complete.
        /// </summary>
        private async Task LoadMetadataAsync(MusicTrack track, CancellationToken token)
        {
            try
            {
                var meta = await metadataService.GetMetadataAsync(track, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                // update UI on UI thread
                Dispatcher.Invoke(() =>
                {
                    lblSongTitle.Text = meta.Title;
                    lblArtist.Text = meta.Artist;
                    lblAlbum.Text = meta.Album;
                    lblFilePath.Text = track.FilePath;
                });
                // start rotating images
                StartImageLoop(meta);
            }
            catch (OperationCanceledException)
            {
                // ignored – cancellation means another song has started playing
            }
            catch (Exception)
            {
                // On any other error, just show basic track information
                Dispatcher.Invoke(() =>
                {
                    lblSongTitle.Text = track.Title;
                    lblArtist.Text = string.Empty;
                    lblAlbum.Text = string.Empty;
                    lblFilePath.Text = track.FilePath;
                });
                StartImageLoop(new SongMetadata
                {
                    FilePath = track.FilePath,
                    Title = track.Title,
                    Artist = string.Empty,
                    Album = string.Empty,
                    AlbumArtUrl = string.Empty,
                    AdditionalImages = new List<string>()
                });
            }
        }

        /// <summary>
        /// Prepares and begins cycling through images for the current song.  If no additional
        /// images are available the album art URL is used.  A default placeholder will be
        /// displayed when neither exist.
        /// </summary>
        private void StartImageLoop(SongMetadata meta)
        {
            imageTimer.Stop();
            currentImages.Clear();
            if (meta.AdditionalImages != null && meta.AdditionalImages.Count > 0)
            {
                currentImages.AddRange(meta.AdditionalImages);
            }
            if (currentImages.Count == 0 && !string.IsNullOrEmpty(meta.AlbumArtUrl))
            {
                currentImages.Add(meta.AlbumArtUrl);
            }
            if (currentImages.Count == 0)
            {
                currentImages.Add(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "default_cover.png"));
            }
            imageIndex = 0;
            if (currentImages.Count > 0)
            {
                SetCoverImage(currentImages[0]);
            }
            if (currentImages.Count > 1)
            {
                imageTimer.Start();
            }
        }

        /// <summary>
        /// Handles the Edit button click event.  Opens the song edit window for the selected
        /// track allowing the user to adjust metadata and manage associated images.
        /// </summary>
        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (lstLibrary.SelectedItem is MusicTrack track)
            {
                // Attempt to retrieve existing metadata; fall back to basic information
                var meta = metadataService.GetCachedMetadata(track.FilePath) ?? new SongMetadata
                {
                    FilePath = track.FilePath,
                    Title = track.Title,
                    Artist = string.Empty,
                    Album = string.Empty,
                    AlbumArtUrl = string.Empty,
                    AdditionalImages = new List<string>()
                };

                var editWin = new SongEditWindow(meta, metadataService)
                {
                    Owner = this
                };
                bool? result = editWin.ShowDialog();
                if (result == true)
                {
                    // Update the library display when the title has changed
                    track.Title = meta.Title;
                    UpdateLibraryUI();
                    SaveLibrary();
                    // If currently playing, refresh the metadata shown on screen
                    if (mediaPlayer.Source != null && mediaPlayer.Source.OriginalString == track.FilePath)
                    {
                        lblSongTitle.Text = meta.Title;
                        lblArtist.Text = meta.Artist;
                        lblAlbum.Text = meta.Album;
                        lblFilePath.Text = track.FilePath;
                        StartImageLoop(meta);
                    }
                }
            }
        }

        #endregion
    }



    //private void MusicPlayer_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    //{
    //    MainWindow p = new MainWindow();
    //    p.Title = "YYYYY";
    //    p.Show();
    //}
}