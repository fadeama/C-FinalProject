using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using Microsoft.Win32;

namespace Telhai.DotNet.PlayerProject
{
    /// <summary>
    /// View model used by the song editing window.  It exposes bindable properties for editing
    /// the title, artist, album and managing a collection of additional images.  Changes are
    /// persisted back to the underlying <see cref="SongMetadata"/> via the
    /// <see cref="MetadataService"/> when the user chooses to save.
    /// </summary>
    public class SongEditViewModel : INotifyPropertyChanged
    {
        private readonly MetadataService _metadataService;
        private readonly SongMetadata _metadata;
        private readonly Action<bool> _closeAction;

        public SongEditViewModel(SongMetadata metadata, MetadataService service, Action<bool> closeAction)
        {
            _metadata = metadata;
            _metadataService = service;
            _closeAction = closeAction;

            // Initialise properties with the current metadata values
            Title = metadata.Title;
            Artist = metadata.Artist;
            Album = metadata.Album;
            AdditionalImages = new ObservableCollection<string>(metadata.AdditionalImages ?? new List<string>());

            AddImageCommand = new DelegateCommand(OnAddImage);
            RemoveImageCommand = new DelegateCommand(OnRemoveImage, _ => SelectedImage != null);
            SaveCommand = new DelegateCommand(OnSave);
            CancelCommand = new DelegateCommand(_ => _closeAction(false));
        }

        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }

        public ObservableCollection<string> AdditionalImages { get; }

        private string? _selectedImage;
        public string? SelectedImage
        {
            get => _selectedImage;
            set
            {
                if (_selectedImage != value)
                {
                    _selectedImage = value;
                    OnPropertyChanged(nameof(SelectedImage));
                    // inform UI that removal command availability may have changed
                    if (RemoveImageCommand is DelegateCommand dc)
                    {
                        dc.RaiseCanExecuteChanged();
                    }
                }
            }
        }

        public ICommand AddImageCommand { get; }
        public ICommand RemoveImageCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }

        private void OnAddImage(object? _)
        {
            // Prompt the user to select image files.  Multiple selections are allowed.
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp";
            dlg.Multiselect = true;
            if (dlg.ShowDialog() == true)
            {
                foreach (string file in dlg.FileNames)
                {
                    try
                    {
                        // Ensure the destination directory exists.  Images are stored in a folder
                        // named "Images" within the application base directory so they are easy
                        // to locate and backup.  A GUID prefix is added to avoid name collisions.
                        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                        string imagesDir = Path.Combine(baseDir, "Images");
                        if (!Directory.Exists(imagesDir))
                        {
                            Directory.CreateDirectory(imagesDir);
                        }
                        string fileName = Path.GetFileName(file);
                        string dest = Path.Combine(imagesDir, Guid.NewGuid().ToString() + "_" + fileName);
                        File.Copy(file, dest, true);
                        AdditionalImages.Add(dest);
                    }
                    catch
                    {
                        // ignore file copy errors
                    }
                }
            }
        }

        private void OnRemoveImage(object? _)
        {
            if (SelectedImage != null)
            {
                string path = SelectedImage;
                AdditionalImages.Remove(path);
                try
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch
                {
                    // ignore deletion errors
                }
                SelectedImage = null;
            }
        }

        private void OnSave(object? _)
        {
            // Copy the edited values back into the metadata model
            _metadata.Title = Title;
            _metadata.Artist = Artist;
            _metadata.Album = Album;
            _metadata.AdditionalImages = new List<string>(AdditionalImages);

            // Update the cache and persist changes
            _metadataService.UpdateMetadata(_metadata);
            // Close the window; set DialogResult to true so the caller knows it saved
            _closeAction(true);
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}