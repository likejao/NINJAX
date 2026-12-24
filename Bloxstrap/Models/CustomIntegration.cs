namespace Bloxstrap.Models
{
    public class CustomIntegration
    {
        public bool Enabled { get; set; } = true;
        public string Name { get; set; } = "";
        public string Location { get; set; } = "";
        public string LaunchArgs { get; set; } = "";
        public bool AutoClose { get; set; } = true;
        public Core.CompanionAppMoment OpenAt { get; set; }
    }
}
