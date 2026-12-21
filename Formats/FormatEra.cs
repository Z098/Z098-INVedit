namespace INVedit.Formats
{
    /// <summary>
    /// The families of Minecraft Java Edition save formats that store items differently. See
    /// ROADMAP.md, "Supported format eras".
    /// </summary>
    public enum FormatEra
    {
        /// <summary>Not determined, or not one of the known formats.</summary>
        Unknown,

        /// <summary>1.7 and older: numeric Short item ids, no DataVersion.</summary>
        A,

        /// <summary>1.8 to 1.12: String item ids, still a top-level Damage.</summary>
        B,

        /// <summary>1.13 to 1.20.4: flattened ids with a "tag" compound.</summary>
        C,

        /// <summary>1.20.5 to 1.21.4: "count" and item components.</summary>
        D,

        /// <summary>1.21.5 to 26.4.1: armor and offhand in the "equipment" compound.</summary>
        E
    }

    /// <summary>Display texts for <see cref="FormatEra"/>.</summary>
    public static class FormatEraText
    {
        /// <summary>The era as shown to the user in messages and labels.</summary>
        /// <param name="era">The era to name.</param>
        /// <returns>The Minecraft version range, or "an unknown format".</returns>
        public static string DisplayName(this FormatEra era)
        {
            switch (era)
            {
                case FormatEra.A: return "Minecraft 1.7 or older";
                case FormatEra.B: return "Minecraft 1.8 to 1.12";
                case FormatEra.C: return "Minecraft 1.13 to 1.20.4";
                case FormatEra.D: return "Minecraft 1.20.5 to 1.21.4";
                case FormatEra.E: return "Minecraft 1.21.5 to 26.4.1";
                default: return "an unknown format";
            }
        }
    }
}
