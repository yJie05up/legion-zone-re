using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace LegionModeControl
{
    public sealed class TrayController : IDisposable
    {
        private readonly Forms.NotifyIcon notifyIcon;
        private readonly Forms.ContextMenuStrip menu;
        private readonly Forms.ToolStripMenuItem headerItem;
        private readonly Dictionary<uint, Forms.ToolStripMenuItem> modeItems = new Dictionary<uint, Forms.ToolStripMenuItem>();
        private readonly Forms.ToolStripMenuItem restoreItem;
        private readonly Action onLeftClick;
        private Drawing.Icon currentIcon;
        private bool disposed;

        public TrayController(
            Action onLeftClick,
            Action onOpenMain,
            Action onOpenSettings,
            Action<uint> onSelectMode,
            Action onRestore,
            Action onExit)
        {
            this.onLeftClick = onLeftClick;

            menu = new Forms.ContextMenuStrip();
            menu.ShowCheckMargin = true;
            menu.ShowImageMargin = false;
            menu.Font = new Drawing.Font("Microsoft YaHei UI", 9.5f, Drawing.FontStyle.Regular);

            headerItem = new Forms.ToolStripMenuItem("Legion 性能控制");
            headerItem.Enabled = false;
            menu.Items.Add(headerItem);
            menu.Items.Add(new Forms.ToolStripSeparator());

            IList<ModeDescriptor> allModes = ModeDescriptor.All;
            for (int i = 0; i < allModes.Count; i++)
            {
                ModeDescriptor desc = allModes[i];
                uint capturedValue = desc.Value;
                Forms.ToolStripMenuItem item = new Forms.ToolStripMenuItem(desc.ChineseName);
                item.ShortcutKeyDisplayString = desc.HotkeyHint;
                item.Click += delegate(object s, EventArgs e)
                {
                    if (onSelectMode != null) onSelectMode(capturedValue);
                };
                modeItems[capturedValue] = item;
                menu.Items.Add(item);
            }

            restoreItem = new Forms.ToolStripMenuItem("恢复原始模式");
            restoreItem.Enabled = false;
            restoreItem.Click += delegate(object s, EventArgs e)
            {
                if (onRestore != null) onRestore();
            };
            menu.Items.Add(restoreItem);

            menu.Items.Add(new Forms.ToolStripSeparator());

            Forms.ToolStripMenuItem openMainItem = new Forms.ToolStripMenuItem("打开控制中心");
            openMainItem.Click += delegate(object s, EventArgs e)
            {
                if (onOpenMain != null) onOpenMain();
            };
            menu.Items.Add(openMainItem);

            Forms.ToolStripMenuItem settingsItem = new Forms.ToolStripMenuItem("设置…");
            settingsItem.Click += delegate(object s, EventArgs e)
            {
                if (onOpenSettings != null) onOpenSettings();
            };
            menu.Items.Add(settingsItem);

            menu.Items.Add(new Forms.ToolStripSeparator());

            Forms.ToolStripMenuItem exitItem = new Forms.ToolStripMenuItem("完全退出");
            exitItem.Click += delegate(object s, EventArgs e)
            {
                if (onExit != null) onExit();
            };
            menu.Items.Add(exitItem);

            currentIcon = AppIconFactory.CreateTrayIcon(null, false);

            notifyIcon = new Forms.NotifyIcon();
            notifyIcon.Icon = currentIcon;
            notifyIcon.Text = "Legion 性能控制";
            notifyIcon.ContextMenuStrip = menu;
            notifyIcon.MouseClick += OnNotifyIconMouseClick;
            notifyIcon.Visible = true;
        }

        private void OnNotifyIconMouseClick(object sender, Forms.MouseEventArgs e)
        {
            if (disposed) return;
            if (e.Button == Forms.MouseButtons.Left)
            {
                if (onLeftClick != null) onLeftClick();
            }
        }

        public void UpdateState(ModeState? state, bool hasSnapshot, uint? snapshotMode, bool isError)
        {
            if (disposed) return;

            uint? effective = state.HasValue ? (uint?)state.Value.Effective : null;

            foreach (KeyValuePair<uint, Forms.ToolStripMenuItem> kv in modeItems)
            {
                kv.Value.Checked = (effective.HasValue && kv.Key == effective.Value);
            }

            restoreItem.Enabled = hasSnapshot;
            if (hasSnapshot && snapshotMode.HasValue)
            {
                restoreItem.Text = "恢复原始模式 · " + ModeDescriptor.GetChineseName(snapshotMode.Value);
            }
            else
            {
                restoreItem.Text = "恢复原始模式";
            }

            string tip;
            if (isError)
            {
                tip = "Legion 性能控制 · 固件不可用";
                headerItem.Text = "Legion 性能控制 · 不可用";
            }
            else if (effective.HasValue)
            {
                string modeName = ModeDescriptor.GetChineseName(effective.Value);
                tip = string.Format(CultureInfo.InvariantCulture, "Legion 性能控制 · {0}", modeName);
                headerItem.Text = "当前：" + modeName;
            }
            else
            {
                tip = "Legion 性能控制 · 读取中";
                headerItem.Text = "Legion 性能控制";
            }

            if (tip.Length > 60) tip = tip.Substring(0, 60);
            notifyIcon.Text = tip;

            Drawing.Icon nextIcon = AppIconFactory.CreateTrayIcon(effective, isError);
            Drawing.Icon prevIcon = currentIcon;
            currentIcon = nextIcon;
            notifyIcon.Icon = nextIcon;
            if (prevIcon != null)
            {
                try { prevIcon.Dispose(); } catch { }
            }
        }

        public static void PositionWindowAsPopover(Window window)
        {
            if (window == null) return;
            NativeInterop.WorkAreaInfo wa = NativeInterop.GetWorkAreaFromCursor();
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd != IntPtr.Zero && wa.Dpi <= 96)
            {
                NativeInterop.WorkAreaInfo winWa = NativeInterop.GetWorkAreaFromWindow(hwnd);
                if (winWa.Dpi > wa.Dpi) wa = winWa;
            }
            double scale = wa.Scale > 0 ? wa.Scale : 1.0;

            double workLeft = wa.WorkArea.Left / scale;
            double workTop = wa.WorkArea.Top / scale;
            double workRight = wa.WorkArea.Right / scale;
            double workBottom = wa.WorkArea.Bottom / scale;

            double w = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
            double h = window.ActualHeight > 0 ? window.ActualHeight : window.DesiredSize.Height;
            if (h <= 0) h = 540;

            double margin = 12.0;
            double targetLeft = workRight - w - margin;
            double targetTop = workBottom - h - margin;

            if (targetLeft < workLeft + margin) targetLeft = workLeft + margin;
            if (targetTop < workTop + margin) targetTop = workTop + margin;

            window.Left = targetLeft;
            window.Top = targetTop;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try
            {
                notifyIcon.Visible = false;
                notifyIcon.Dispose();
            }
            catch { }
            try { menu.Dispose(); } catch { }
            if (currentIcon != null)
            {
                try { currentIcon.Dispose(); } catch { }
                currentIcon = null;
            }
        }
    }
}
