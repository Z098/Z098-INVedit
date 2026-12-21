namespace INVedit.Formats
{
    /// <summary>
    /// The items that the editors treat specially. The era adapter tells which one a stack is,
    /// so no caller compares item ids itself.
    /// </summary>
    public enum ItemKind
    {
        /// <summary>Any item without special editing, including unknown ones.</summary>
        Other,

        /// <summary>A book and quill.</summary>
        WritableBook,

        /// <summary>A signed book.</summary>
        WrittenBook,

        /// <summary>A mob or player head, which can name an owner.</summary>
        PlayerHead,

        /// <summary>A piece of leather armor, which can be dyed.</summary>
        LeatherArmor
    }
}
