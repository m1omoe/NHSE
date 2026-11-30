using Foundation;
using Microsoft.Maui.ApplicationModel;
using UIKit;
using UniformTypeIdentifiers;

namespace NHSE.iOS;

/// <summary>
/// 自研 iOS 选择器：直接用 UIDocumentPickerViewController，不再走 CommunityToolkit
/// （真机上选不了文件夹，疑其取当前 VC / 事件释放路径不可控，换成苹果原生标准写法）。
/// 文件夹模式：内容类型只给 Folder——在选择器里进入目标文件夹后点右上角「打开」即选中。
/// 返回的 NSUrl 是 security-scoped 的，调用方须 StartAccessing 后再按路径读写。
/// picker 与 delegate 用静态强引用持有到回调结束，防止被 GC 提前回收导致回调丢失。
/// </summary>
public static class IosFolderPicker
{
    private static UIDocumentPickerViewController? _activePicker;
    private static PickerDelegate? _activeDelegate;

    public static Task<NSUrl?> PickFolderAsync() => PickAsync(folder: true);

    public static Task<NSUrl?> PickFileAsync() => PickAsync(folder: false);

    private static Task<NSUrl?> PickAsync(bool folder)
    {
        var tcs = new TaskCompletionSource<NSUrl?>(TaskCreationOptions.RunContinuationsAsynchronously);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                var vc = TopViewController()
                    ?? throw new InvalidOperationException("找不到当前界面，无法弹出选择器。");
                var types = folder ? new[] { UTTypes.Folder } : new[] { UTTypes.Item };
                var picker = new UIDocumentPickerViewController(types);
                picker.AllowsMultipleSelection = false;
                var del = new PickerDelegate(tcs);
                picker.Delegate = del;
                _activePicker = picker;
                _activeDelegate = del;
                vc.PresentViewController(picker, true, null);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });
        return tcs.Task;
    }

    private static UIViewController? TopViewController()
    {
        var vc = Platform.GetCurrentUIViewController();
        while (vc?.PresentedViewController is { } presented)
            vc = presented;
        return vc;
    }

    private sealed class PickerDelegate(TaskCompletionSource<NSUrl?> tcs) : UIDocumentPickerDelegate
    {
        public override void DidPickDocuments(UIDocumentPickerViewController controller, NSUrl[] urls)
        {
            Release();
            tcs.TrySetResult(urls.Length > 0 ? urls[0] : null);
        }

        public override void WasCancelled(UIDocumentPickerViewController controller)
        {
            Release();
            tcs.TrySetResult(null);
        }

        private static void Release()
        {
            _activePicker = null;
            _activeDelegate = null;
        }
    }
}
