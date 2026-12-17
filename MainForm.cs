using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace VTT2TXT
{
    public partial class MainForm : Form
    {
        string[] extensions = { ".vtt", ".srt" };

        public MainForm()
        {
            InitializeComponent();
            InitializeUI();
            Btn_Filter_Click(Btn_Filter, EventArgs.Empty);
        }

        private void InitializeUI()
        {
            Text = $"VTT2TXT v{GetApplicationVersion()} by CHL";
            Lbl_Path.Text = AppContext.BaseDirectory;
            ConfigurePathLabel();
            ConfigureDragDrop();
        }

        private static string GetApplicationVersion()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            string infoVersion = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion;

            if (!string.IsNullOrWhiteSpace(infoVersion))
            {
                return StripBuildMetadata(infoVersion);
            }

            Version assemblyVersion = assembly.GetName().Version;
            return assemblyVersion != null ? assemblyVersion.ToString(3) : "0.0.0";
        }

        private static string StripBuildMetadata(string version)
        {
            int metadataIndex = version.IndexOf('+');
            return metadataIndex >= 0 ? version.Substring(0, metadataIndex) : version;
        }

        private void ConfigurePathLabel()
        {
            Lbl_Path.Cursor = Cursors.Hand;
            Lbl_Path.DoubleClick += Lbl_Path_DoubleClick;
        }

        private void ConfigureDragDrop()
        {
            Lbl_Path.AllowDrop = true;
            Lbl_Path.DragEnter += HandleFileDragEnter;
            Lbl_Path.DragDrop += Lbl_Path_DragDrop;

            Lbx_Files.AllowDrop = true;
            Lbx_Files.DragEnter += HandleFileDragEnter;
            Lbx_Files.DragDrop += Lbx_Files_DragDrop;
        }

        private void Lbl_Path_DoubleClick(object sender, EventArgs e)
        {
            string directoryPath = Lbl_Path.Text.Trim();
            if (!IsValidDirectory(directoryPath))
            {
                MessageBox.Show("目錄路徑無效或不存在！", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = directoryPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"無法開啟目錄：{ex.Message}", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void HandleFileDragEnter(object sender, DragEventArgs e)
        {
            // Always use Copy so holding Shift never asks Explorer to move or delete source files.
            e.Effect = HasFileDropData(e) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void Lbl_Path_DragDrop(object sender, DragEventArgs e)
        {
            ApplyDroppedPaths(e, autoSelectFiles: false);
        }

        private void Lbx_Files_DragDrop(object sender, DragEventArgs e)
        {
            ApplyDroppedPaths(e, autoSelectFiles: true);
        }

        private void ApplyDroppedPaths(DragEventArgs e, bool autoSelectFiles)
        {
            if (!HasFileDropData(e))
            {
                return;
            }

            string[] droppedPaths = e.Data.GetData(DataFormats.FileDrop) as string[];
            FileDropResult dropResult = FileDropResolver.Resolve(droppedPaths);
            if (!dropResult.HasDirectory)
            {
                return;
            }

            SwitchWorkingDirectory(dropResult.DirectoryPath);

            if (!autoSelectFiles || !dropResult.HasFiles)
            {
                return;
            }

            SelectFilesInListBox(dropResult.FileNames);

            if (ShouldAutoConvertOnDrop(e) && HasSelectedFiles())
            {
                ConvertSelectedFiles();
            }
        }

        private void SwitchWorkingDirectory(string directoryPath)
        {
            UpdateExtensions();
            Lbl_Path.Text = directoryPath;
            FillListboxWithFiles(directoryPath);
        }

        private void SelectFilesInListBox(IReadOnlySet<string> targetFileNames)
        {
            Lbx_Files.BeginUpdate();
            try
            {
                Lbx_Files.ClearSelected();
                int firstSelectedIndex = -1;

                for (int i = 0; i < Lbx_Files.Items.Count; i++)
                {
                    if (!IsTargetFileItem(Lbx_Files.Items[i], targetFileNames))
                    {
                        continue;
                    }

                    Lbx_Files.SetSelected(i, true);
                    if (firstSelectedIndex == -1)
                    {
                        firstSelectedIndex = i;
                    }
                }

                if (firstSelectedIndex >= 0)
                {
                    Lbx_Files.TopIndex = firstSelectedIndex;
                    Lbx_Files.Focus();
                }
            }
            finally
            {
                Lbx_Files.EndUpdate();
            }
        }

        private bool ShouldAutoConvertOnDrop(DragEventArgs e)
        {
            return Chk_AutoConvertOnDrop.Checked || IsShiftKeyHeld(e);
        }

        private bool HasSelectedFiles()
        {
            return Lbx_Files.SelectedItems.Count > 0;
        }

        private static bool IsShiftKeyHeld(DragEventArgs e)
        {
            const int ShiftKeyMask = 4;
            return (e.KeyState & ShiftKeyMask) == ShiftKeyMask;
        }

        private static bool IsValidDirectory(string directoryPath)
        {
            return !string.IsNullOrWhiteSpace(directoryPath) && Directory.Exists(directoryPath);
        }

        private static bool HasFileDropData(DragEventArgs e)
        {
            return e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop);
        }

        private static bool IsTargetFileItem(object item, IReadOnlySet<string> targetFileNames)
        {
            string fileName = item?.ToString();
            return !string.IsNullOrEmpty(fileName) && targetFileNames.Contains(fileName);
        }

        // 改為傳入傳入，跟GUI解耦合
        private void UpdateExtensions()
        {
            string filterText = Tbx_Filter.Text;

            if (!string.IsNullOrWhiteSpace(filterText))
            {
                extensions = new string[] { };

                string[] filterParts = filterText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                // extract extension names start with '*.' and update extensions array
                extensions = filterParts
                    .Where(f => f.StartsWith("*."))
                    .Select(f => f.Substring(1)) // strip '*', keep extension name only
                    .ToArray();
            }
        }

        

        

        

        private void Btn_SetPath_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
            {
                Description = "選擇一個目錄"
            })
            {
                if (folderBrowserDialog.ShowDialog() == DialogResult.OK)
                {
                    Lbl_Path.Text = folderBrowserDialog.SelectedPath;
                    FillListboxWithFiles(Lbl_Path.Text);
                }
            }
        }

        private void Btn_Filter_Click(object sender, EventArgs e)
        {
            UpdateExtensions();

            FillListboxWithFiles(Lbl_Path.Text);
        }

        private void FillListboxWithFiles(string tgt_path)
        {
            try
            {
                var files = Directory.GetFiles(tgt_path)
                    .Where(file => extensions.Contains(Path.GetExtension(file).ToLower()));

                if (orderByCreateTm.Checked)
                {
                    files = files.OrderByDescending(file => File.GetCreationTime(file));
                }

                Lbx_Files.Items.Clear();

                foreach (var file in files)
                {
                    Lbx_Files.Items.Add(Path.GetFileName(file));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"讀取檔案失敗：{ex.Message}", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Btn_ConvSelected_Click(object sender, EventArgs e)
        {
            if (!HasSelectedFiles())
            {
                MessageBox.Show("請先選擇至少一個檔案！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ConvertSelectedFiles();
        }

        private void ConvertSelectedFiles()
        {
            string directoryPath = Lbl_Path.Text.Trim();
            if (!IsValidDirectory(directoryPath))
            {
                MessageBox.Show("目錄路徑無效或不存在！", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            int convertedCount = 0;
            foreach (var item in Lbx_Files.SelectedItems)
            {
                string fileName = item.ToString();
                string fullFilePath = Path.Combine(directoryPath, fileName);

                if (File.Exists(fullFilePath))
                {
                    Vtt2TxtConverter.ProcessSubtitleFile(fullFilePath);
                    convertedCount++;
                }
                else
                {
                    MessageBox.Show($"檔案不存在：{fullFilePath}", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            MessageBox.Show($"檔案轉換完成（共 {convertedCount} 個檔案）");
        }

        private void Btn_ConvAll_Click(object sender, EventArgs e)
        {
            if (Lbx_Files.Items.Count == 0)
            {
                MessageBox.Show("該目錄無符合過濾規則的檔案！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string directoryPath = Lbl_Path.Text.Trim();

            if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath))
            {
                MessageBox.Show("目錄路徑無效或不存在！", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            foreach (var item in Lbx_Files.Items)
            {
                string fileName = item.ToString();
                string fullFilePath = Path.Combine(directoryPath, fileName);

                if (File.Exists(fullFilePath))
                {
                    Vtt2TxtConverter.ProcessSubtitleFile(fullFilePath);
                }
                else
                {
                    MessageBox.Show($"檔案不存在：{fullFilePath}", "錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }

            MessageBox.Show("檔案轉換完成");
        }
    }
}
