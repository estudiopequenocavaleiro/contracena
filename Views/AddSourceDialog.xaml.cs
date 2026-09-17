using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PresentationApp.Capture;
using PresentationApp.Models;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Views;

/// <summary>
/// Dialog to add a new source to a scene (window, monitor, region, or image).
/// </summary>
public partial class AddSourceDialog : Window
{
    public SourceBase? Result { get; private set; }

    private Rect _selectedRegion;
    private string _selectedImagePath = string.Empty;

    public AddSourceDialog()
    {
        LoggingService.Log("AddSourceDialog: Starting initialization");
        InitializeComponent();
        LoggingService.Log("AddSourceDialog: InitializeComponent done");

        // Load available windows - wrap entire block to prevent crash
        try
        {
            var windows = CaptureManager.Instance.GetAvailableWindows();
            if (lstWindows != null)
            {
                lstWindows.ItemsSource = windows;
                LoggingService.Log($"Loaded {windows.Count} windows in AddSourceDialog");
            }
            else
            {
                LoggingService.LogError("lstWindows is null in AddSourceDialog", new Exception("lstWindows reference is null"));
            }
        }
        catch (Exception ex)
        {
            LoggingService.LogError("Failed to load windows in AddSourceDialog", ex);
            // Don't show MessageBox here - let caller handle it
            // Just log and continue with empty list
            if (lstWindows != null)
            {
                lstWindows.ItemsSource = new List<object>();
            }
        }
    }

    private void TypeChanged(object sender, RoutedEventArgs e)
    {
        if (gridWindow == null || gridMonitor == null || gridRegion == null || gridImage == null) return;

        gridWindow.Visibility = rbWindow.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        gridMonitor.Visibility = rbMonitor.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        gridRegion.Visibility = rbRegion.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        gridImage.Visibility = rbImage.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SelectRegionClick(object sender, RoutedEventArgs e)
    {
        // For MVP: ask user to type coordinates or use a simple input
        // In a real implementation, we'd use a fullscreen overlay
        var input = Microsoft.VisualBasic.Interaction.InputBox(
            "Digite as coordenadas da região (X,Y,Largura,Altura):\nExemplo: 100,100,800,600",
            "Selecionar Região",
            "0,0,800,600");

        if (!string.IsNullOrWhiteSpace(input))
        {
            var parts = input.Split(',');
            if (parts.Length == 4 &&
                int.TryParse(parts[0], out var x) &&
                int.TryParse(parts[1], out var y) &&
                int.TryParse(parts[2], out var w) &&
                int.TryParse(parts[3], out var h))
            {
                _selectedRegion = new Rect(x, y, w, h);
                txtRegion.Text = $"Região: {x},{y} - {w}x{h}";
            }
        }
    }

    private void SelectImageClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Imagens (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|Todos os arquivos|*.*",
            Title = "Selecionar Imagem"
        };

        if (dlg.ShowDialog() == true)
        {
            _selectedImagePath = dlg.FileName;
            txtImage.Text = System.IO.Path.GetFileName(_selectedImagePath);
        }
    }

    private void CancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void AddClick(object sender, RoutedEventArgs e)
    {
        try
        {
            // Protect against null references
            if (lstWindows == null || txtRegion == null || txtImage == null)
            {
                MessageBox.Show("Erro interno: elementos da janela não foram inicializados.", "Erro",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (rbWindow.IsChecked == true)
            {
                if (lstWindows.SelectedItem is WindowInfo info)
                {
                    Result = new WindowSource
                    {
                        Name = info.Title,
                        WindowHandle = info.Handle,
                        ProcessName = info.ProcessName,
                        WindowTitle = info.Title,
                        Bounds = new Rect(info.Left, info.Top, info.Width, info.Height)
                    };
                    LoggingService.Log($"Source added: Window - {info.Title}");
                }
                else
                {
                    MessageBox.Show("Selecione uma janela primeiro.", "Atenção",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            else if (rbMonitor.IsChecked == true)
            {
                Result = new MonitorSource
                {
                    Name = "Monitor Principal"
                };
                LoggingService.Log("Source added: Monitor");
            }
            else if (rbRegion.IsChecked == true)
            {
                if (_selectedRegion.Width > 0 && _selectedRegion.Height > 0)
                {
                    Result = new RegionSource
                    {
                        Name = $"Região {_selectedRegion.Width}x{_selectedRegion.Height}",
                        Region = _selectedRegion
                    };
                    LoggingService.Log($"Source added: Region {_selectedRegion}");
                }
                else
                {
                    MessageBox.Show("Selecione uma região primeiro.", "Atenção",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }
            else if (rbImage.IsChecked == true)
            {
                if (!string.IsNullOrEmpty(_selectedImagePath))
                {
                    var source = new ImageSource
                    {
                        Name = System.IO.Path.GetFileName(_selectedImagePath),
                        FilePath = _selectedImagePath
                    };
                    source.LoadImage();
                    Result = source;
                    LoggingService.Log($"Source added: Image - {_selectedImagePath}");
                }
                else
                {
                    MessageBox.Show("Selecione uma imagem primeiro.", "Atenção",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            LoggingService.LogError("AddSourceDialog failed", ex);
            MessageBox.Show($"Erro ao adicionar fonte: {ex.Message}", "Erro",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
