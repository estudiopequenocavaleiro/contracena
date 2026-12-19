using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PresentationApp.Capture;
using PresentationApp.Models;
using PresentationApp.Infrastructure.Logging;

namespace PresentationApp.Views;

/// <summary>
/// Dialog to add a new source to a scene (window, monitor, or image).
/// </summary>
public partial class AddSourceDialog : Window
{
    public SourceBase? Result { get; private set; }


    private string _selectedImagePath = string.Empty;

    public AddSourceDialog()
    {
        LoggingService.Log("AddSourceDialog: Starting initialization");
        InitializeComponent();
        var monitors = MonitorCatalog.GetMonitors();
        lstMonitors.ItemsSource = monitors;
        lstMonitors.SelectedItem = monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors.FirstOrDefault();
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
        if (gridWindow == null || gridMonitor == null || gridImage == null) return;

        gridWindow.Visibility = rbWindow.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        gridMonitor.Visibility = rbMonitor.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        gridImage.Visibility = rbImage.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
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
            if (lstWindows == null || txtImage == null)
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
                if (lstMonitors.SelectedItem is not MonitorInfo monitor)
                {
                    MessageBox.Show("Selecione um monitor primeiro.", "Atenção");
                    return;
                }
                Result = new MonitorSource
                {
                    Name = monitor.Label,
                    DeviceName = monitor.DeviceName,
                    MonitorIndex = lstMonitors.SelectedIndex,
                    Bounds = new Rect(0, 0, monitor.Bounds.Width, monitor.Bounds.Height)
                };
                LoggingService.Log("Source added: Monitor");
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
