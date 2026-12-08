using System.Runtime.InteropServices;

namespace Unlinker;

internal static class RecycleBin
{
    private const uint Silent = 0x0004;
    private const uint NoConfirmation = 0x0010;
    private const uint NoErrorUi = 0x0400;
    private const uint NoConnectedElements = 0x2000;
    private const uint RecycleOnDelete = 0x00080000;
    private const uint EarlyFailure = 0x00100000;

    internal static void MoveFile(string path)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal)
            || new DriveInfo(Path.GetPathRoot(path)!).DriveType != DriveType.Fixed)
            throw new IOException("휴지통을 사용할 수 있는 로컬 고정 드라이브의 파일만 이동할 수 있습니다.");

        FileOperations.ValidateFile(path);

        Guid shellItemId = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");
        Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path, 0, in shellItemId, out nint item));
        IFileOperation? operation = null;
        try
        {
            var operationType = Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09"), true)!;
            operation = (IFileOperation)Activator.CreateInstance(operationType)!;
            var result = new RecycleProgress();
            operation.SetOperationFlags(Silent | NoConfirmation | NoErrorUi | NoConnectedElements
                | RecycleOnDelete | EarlyFailure);
            operation.DeleteItem(item, result);
            operation.PerformOperations();
            operation.GetAnyOperationsAborted(out bool aborted);

            if (result.Failure < 0 && !result.RefusedPermanentDelete)
                Marshal.ThrowExceptionForHR(result.Failure);
            if (aborted || !result.Recycled)
                throw new IOException("파일을 휴지통으로 이동할 수 없습니다.");
        }
        catch (COMException error)
        {
            throw new IOException($"파일을 휴지통으로 이동할 수 없습니다. (Windows 오류 0x{error.HResult:X8})", error);
        }
        finally
        {
            if (operation is not null)
                Marshal.ReleaseComObject(operation);
            Marshal.Release(item);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, nint bindContext, in Guid interfaceId,
        out nint item);

    [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperation
    {
        void Advise(IFileOperationProgressSink sink, out uint cookie);
        void Unadvise(uint cookie);
        void SetOperationFlags(uint flags);
        void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);
        void SetProgressDialog(nint dialog);
        void SetProperties(nint properties);
        void SetOwnerWindow(nint owner);
        void ApplyPropertiesToItem(nint item);
        void ApplyPropertiesToItems(nint items);
        void RenameItem(nint item, [MarshalAs(UnmanagedType.LPWStr)] string name, IFileOperationProgressSink sink);
        void RenameItems(nint items, [MarshalAs(UnmanagedType.LPWStr)] string name);
        void MoveItem(nint item, nint destination, [MarshalAs(UnmanagedType.LPWStr)] string? name, IFileOperationProgressSink sink);
        void MoveItems(nint items, nint destination);
        void CopyItem(nint item, nint destination, [MarshalAs(UnmanagedType.LPWStr)] string? name, IFileOperationProgressSink sink);
        void CopyItems(nint items, nint destination);
        void DeleteItem(nint item, IFileOperationProgressSink sink);
        void DeleteItems(nint items);
        void NewItem(nint destination, uint attributes, [MarshalAs(UnmanagedType.LPWStr)] string name,
            [MarshalAs(UnmanagedType.LPWStr)] string? templateName, IFileOperationProgressSink sink);
        void PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
    }
}

[ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFileOperationProgressSink
{
    [PreserveSig] int StartOperations();
    [PreserveSig] int FinishOperations(int result);
    [PreserveSig] int PreRenameItem(uint flags, nint item, nint name);
    [PreserveSig] int PostRenameItem(uint flags, nint item, nint name, int result, nint createdItem);
    [PreserveSig] int PreMoveItem(uint flags, nint item, nint destination, nint name);
    [PreserveSig] int PostMoveItem(uint flags, nint item, nint destination, nint name, int result, nint createdItem);
    [PreserveSig] int PreCopyItem(uint flags, nint item, nint destination, nint name);
    [PreserveSig] int PostCopyItem(uint flags, nint item, nint destination, nint name, int result, nint createdItem);
    [PreserveSig] int PreDeleteItem(uint flags, nint item);
    [PreserveSig] int PostDeleteItem(uint flags, nint item, int result, nint createdItem);
    [PreserveSig] int PreNewItem(uint flags, nint destination, nint name);
    [PreserveSig] int PostNewItem(uint flags, nint destination, nint name, nint template, uint attributes, int result, nint createdItem);
    [PreserveSig] int UpdateProgress(uint total, uint completed);
    [PreserveSig] int ResetTimer();
    [PreserveSig] int PauseTimer();
    [PreserveSig] int ResumeTimer();
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
internal sealed class RecycleProgress : IFileOperationProgressSink
{
    private const uint DeleteRecycleIfPossible = 0x0080;
    private const int Abort = unchecked((int)0x80004004);

    internal bool Recycled { get; private set; }
    internal bool RefusedPermanentDelete { get; private set; }
    internal int Failure { get; private set; }

    public int PreDeleteItem(uint flags, nint item)
    {
        // Reject any delete attempt for which the Shell cleared the recycle flag.
        if ((flags & DeleteRecycleIfPossible) != 0)
            return 0;

        RefusedPermanentDelete = true;
        return Abort;
    }

    public int PostDeleteItem(uint flags, nint item, int result, nint createdItem)
    {
        if (result < 0)
            Failure = result;

        // The Shell supplies a new item only when it has entered the Recycle Bin.
        Recycled = result >= 0 && createdItem != 0;
        return 0;
    }

    public int StartOperations() => 0;
    public int FinishOperations(int result) => 0;
    public int PreRenameItem(uint flags, nint item, nint name) => Abort;
    public int PostRenameItem(uint flags, nint item, nint name, int result, nint createdItem) => 0;
    public int PreMoveItem(uint flags, nint item, nint destination, nint name) => Abort;
    public int PostMoveItem(uint flags, nint item, nint destination, nint name, int result, nint createdItem) => 0;
    public int PreCopyItem(uint flags, nint item, nint destination, nint name) => Abort;
    public int PostCopyItem(uint flags, nint item, nint destination, nint name, int result, nint createdItem) => 0;
    public int PreNewItem(uint flags, nint destination, nint name) => Abort;
    public int PostNewItem(uint flags, nint destination, nint name, nint template, uint attributes, int result, nint createdItem) => 0;
    public int UpdateProgress(uint total, uint completed) => 0;
    public int ResetTimer() => 0;
    public int PauseTimer() => 0;
    public int ResumeTimer() => 0;
}
