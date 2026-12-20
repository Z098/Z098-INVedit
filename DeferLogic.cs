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
        /// A disposed host skips the action. An exception in the action is logged and shown to
        /// the user; it never reaches the global exception handler, so a failed deferred action
        /// cannot crash the app.
        /// </summary>
        public static void AfterClose(Control host, Action before, Action action)
        {
            if (before != null) before();
            if (action == null || host == null || host.IsDisposed) return;
            if (!host.IsHandleCreated) { Guarded(action); return; }
            host.BeginInvoke((Action)(() => Guarded(action)));
        }

        /// <summary>Runs the action; on failure logs and shows the error. Never throws.</summary>
        /// <param name="action">The work to run.</param>
        public static void Guarded(Action action)
        {
            try { action(); }
            catch (Exception ex)
            {
                try { Diagnostics.ShowError("The operation could not be completed.", ex); }
                catch (Exception) { }
            }
        }
    }
}
