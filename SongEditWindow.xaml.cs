using System;
using System.Windows;

namespace Telhai.DotNet.PlayerProject
{
    /// <summary>
    /// Interaction logic for SongEditWindow.xaml
    /// </summary>
    public partial class SongEditWindow : Window
    {
        public SongEditWindow(SongMetadata metadata, MetadataService service)
        {
            InitializeComponent();
            // The view model is created here and provided with a callback to close the window.
            SongEditViewModel vm = new SongEditViewModel(metadata, service, result =>
            {
                // Set the DialogResult based on whether the user saved (true) or cancelled (false)
                this.DialogResult = result;
                this.Close();
            });
            DataContext = vm;
        }
    }
}