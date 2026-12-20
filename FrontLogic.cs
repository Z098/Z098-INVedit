using System.Windows.Forms;

namespace INVedit
{
    /// <summary>Applies the 'Keep INVedit in front of other programs' option to the main window and its owned windows.</summary>
    public static class FrontLogic
    {
        /// <summary>Sets TopMost on the main window and every given owned window. Null and disposed forms are skipped.</summary>
        public static void Apply(Form main, bool front, params Form[] owned)
        {
            if (main != null && !main.IsDisposed) main.TopMost = front;
            if (owned == null) return;
            foreach (Form f in owned)
                if (f != null && !f.IsDisposed) f.TopMost = front;
        }
    }
}
