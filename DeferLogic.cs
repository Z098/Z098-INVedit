using System;
using System.Windows.Forms;

namespace INVedit
{
    /// <summary>Runs work after a drop-down menu has closed, so dialogs never appear underneath it.</summary>
    public static class DeferLogic
    {
        /// <summary>
        /// Runs 'before' now (e.g. close the menu), then runs 'action' from the host's message queue so the
        /// menu is gone first. If the host has no window handle yet, the action runs immediately after 'before'.
        /// A disposed host skips the action.
        /// </summary>
        public static void AfterClose(Control host, Action before, Action action)
        {
            if (before != null) before();
            if (action == null || host == null || host.IsDisposed) return;
            if (!host.IsHandleCreated) { action(); return; }
            host.BeginInvoke(action);
        }
    }
}
