namespace Bloxstrap.Models
{
    public class FastFlag
    {
        // public bool Enabled { get; set; }
        public string Name { get; set; } = null!;
        public string Value { get; set; } = null!;
        public string Status => Core.FlagAllowlist.IsAccepted(Name) ? Strings.Menu_FastFlagEditor_Status_Accepted : Strings.Menu_FastFlagEditor_Status_Ignored;
    }
}
