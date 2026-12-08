using System.ComponentModel;

namespace Unlinker;

internal sealed class MainForm : Form
{
    private readonly TextBox filePath = new() { Dock = DockStyle.Fill, ReadOnly = true };
    private readonly Label status = new() { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 8, 3, 8) };
    private readonly ListView users = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        HideSelection = false,
        MultiSelect = false
    };
    private readonly Button browse = new() { Text = "파일 선택…", AutoSize = true };
    private readonly Button reload = new() { Text = "다시 확인", AutoSize = true };
    private readonly Button closeApp = new() { Text = "앱 닫기 요청", AutoSize = true };
    private readonly Button forceClose = new() { Text = "강제 종료…", AutoSize = true };
    private readonly Button unlockAndDelete = new() { Text = "잠금 해제 후 삭제…", AutoSize = true };
    private readonly Button deleteFile = new() { Text = "파일 삭제…", AutoSize = true };
    private readonly Button explorerMenu = new() { AutoSize = true };
    private bool busy;
    private bool fileFound;

    internal MainForm(string? initialPath)
    {
        Text = "Unlinker";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(730, 405);
        MinimumSize = new Size(690, 360);
        AutoScaleMode = AutoScaleMode.Dpi;

        users.Columns.Add("파일을 사용 중인 프로그램", 320);
        users.Columns.Add("PID", 95);
        users.Columns.Add("종류", 170);
        users.SelectedIndexChanged += (_, _) => UpdateButtons();

        var fileRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fileRow.Controls.Add(filePath, 0, 0);
        fileRow.Controls.Add(browse, 1, 0);
        filePath.Margin = new Padding(3, 7, 6, 3);
        filePath.AccessibleName = "선택한 파일 경로";

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0, 7, 0, 0)
        };
        actions.Controls.AddRange([reload, closeApp, forceClose, deleteFile, unlockAndDelete, explorerMenu]);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(12)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(fileRow, 0, 0);
        layout.Controls.Add(status, 0, 1);
        layout.Controls.Add(users, 0, 2);
        layout.Controls.Add(actions, 0, 3);
        Controls.Add(layout);

        browse.Click += async (_, _) =>
        {
            using var dialog = new OpenFileDialog { Title = "잠금을 확인할 파일 선택", CheckFileExists = true, DereferenceLinks = false };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                await LoadFileAsync(dialog.FileName);
        };
        reload.Click += async (_, _) => await RunAsync(() => ScanAsync(filePath.Text));
        closeApp.Click += async (_, _) => await CloseSelectedAsync(force: false);
        forceClose.Click += async (_, _) => await CloseSelectedAsync(force: true);
        deleteFile.Click += async (_, _) => await DeleteAsync();
        unlockAndDelete.Click += async (_, _) => await UnlockAndDeleteAsync();
        explorerMenu.Click += (_, _) =>
        {
            try
            {
                bool enable = !ExplorerMenu.IsInstalled();
                ExplorerMenu.SetInstalled(enable);
                UpdateMenuButton();
                MessageBox.Show(this, enable
                    ? "탐색기에서 파일 하나를 우클릭한 뒤 ‘Unlinker로 파일 잠금 확인’을 선택하세요. Windows 11에서는 ‘추가 옵션 표시’에 있습니다."
                    : "탐색기 메뉴에서 Unlinker를 제거했습니다.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception error) when (FileOperations.IsOperationError(error))
            {
                ShowError(error);
            }
        };

        status.Text = "잠금을 확인할 파일을 선택하세요.";
        UpdateMenuButton();
        UpdateButtons();

        if (!string.IsNullOrWhiteSpace(initialPath))
            Shown += async (_, _) => await LoadFileAsync(initialPath);
    }

    private FileUser? SelectedUser => users.SelectedItems.Count == 1
        ? users.SelectedItems[0].Tag as FileUser
        : null;

    private void UpdateMenuButton() => explorerMenu.Text = ExplorerMenu.IsInstalled()
        ? "탐색기 메뉴 해제"
        : "탐색기 메뉴 추가";

    private void UpdateButtons()
    {
        browse.Enabled = !busy;
        reload.Enabled = !busy && filePath.TextLength > 0;
        deleteFile.Enabled = !busy && fileFound;
        explorerMenu.Enabled = !busy;
        bool canClose = !busy && SelectedUser is { } user && FileOperations.CanClose(user);
        closeApp.Enabled = canClose;
        forceClose.Enabled = canClose;
        unlockAndDelete.Enabled = fileFound && canClose;
    }

    private Task LoadFileAsync(string path) => RunAsync(async () =>
    {
        string fullPath = FileOperations.NormalizePath(path);
        filePath.Text = fullPath;
        await ScanAsync(fullPath);
    });

    private async Task ScanAsync(string path, string? previousResult = null)
    {
        users.Items.Clear();
        fileFound = false;
        status.Text = "파일 사용 상태를 확인하는 중…";

        var result = await Task.Run(() =>
        {
            var attributes = FileOperations.ValidateFile(path);
            string deletion = FileOperations.DescribeDeletion(path, attributes);
            try
            {
                return (Deletion: deletion, Users: RestartManager.FindUsers(path), Error: (string?)null);
            }
            catch (Win32Exception error)
            {
                return (Deletion: deletion, Users: Array.Empty<FileUser>(),
                    Error: $"프로세스 조회 실패 (Windows 오류 {error.NativeErrorCode})\n{error.Message}");
            }
        });

        if (IsDisposed)
            return;

        fileFound = true;
        var items = result.Users.Select(user => new ListViewItem(
            [user.Name, user.Pid.ToString(), user.TypeName]) { Tag = user }).ToArray();
        users.Items.AddRange(items);

        string listStatus = result.Error ?? (items.Length > 0
            ? $"Windows가 확인한 사용 프로세스 {items.Length}개"
            : "Windows가 확인한 사용 프로세스가 없습니다.");
        status.Text = string.Join(Environment.NewLine,
            new[] { previousResult, result.Deletion, listStatus }.OfType<string>());
    }

    private async Task CloseSelectedAsync(bool force)
    {
        if (SelectedUser is not { } user)
            return;

        if (force && !ConfirmForceClose(user))
            return;

        string path = filePath.Text;
        await RunAsync(async () =>
        {
            var result = await Task.Run(() => FileOperations.CloseUser(path, user, force));
            await ScanAsync(path, result.Message);
        });
    }

    private bool ConfirmForceClose(FileUser user, string? closeResult = null)
    {
        string message = $"{user.Name} (PID {user.Pid}) 프로세스를 강제 종료하시겠습니까?\n저장하지 않은 작업을 잃을 수 있습니다.";
        if (closeResult is not null)
            message = $"{closeResult}\n\n{message}";

        return MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    private async Task DeleteAsync()
    {
        string path = filePath.Text;
        if (!ConfirmRecycle($"다음 파일을 휴지통으로 이동하시겠습니까?\n\n{path}"))
            return;

        await RunAsync(() =>
        {
            RecycleFile(path);
            return Task.CompletedTask;
        });
    }

    private async Task UnlockAndDeleteAsync()
    {
        if (SelectedUser is not { } user)
            return;

        string path = filePath.Text;
        if (!ConfirmRecycle($"{user.Name} (PID {user.Pid})에 닫기 요청을 보내고, 잠금 해제 후 파일을 휴지통으로 이동하시겠습니까?\n\n{path}"))
            return;

        await RunAsync(async () =>
        {
            var result = await Task.Run(() => FileOperations.CloseUser(path, user, force: false));
            if (IsDisposed)
                return;

            if (!result.Released && ConfirmForceClose(user, result.Message))
                result = await Task.Run(() => FileOperations.CloseUser(path, user, force: true));

            if (IsDisposed)
                return;

            if (!result.Released)
            {
                await ScanAsync(path, result.Message);
                return;
            }

            RecycleFile(path);
        });
    }

    private bool ConfirmRecycle(string message) =>
        MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    private void RecycleFile(string path)
    {
        RecycleBin.MoveFile(path);
        users.Items.Clear();
        fileFound = false;
        status.Text = "파일을 휴지통으로 이동했습니다.";
    }

    private async Task RunAsync(Func<Task> action)
    {
        busy = true;
        UseWaitCursor = true;
        UpdateButtons();
        try
        {
            await action();
        }
        catch (Exception error) when (FileOperations.IsOperationError(error))
        {
            if (!IsDisposed)
            {
                status.Text = error.Message;
                ShowError(error);
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                busy = false;
                UseWaitCursor = false;
                UpdateButtons();
            }
        }
    }

    private void ShowError(Exception error) =>
        MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
}
