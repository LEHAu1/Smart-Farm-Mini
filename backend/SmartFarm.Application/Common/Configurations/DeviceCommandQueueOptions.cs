namespace SmartFarm.Application.Common.Configurations
{
    public sealed class DeviceCommandQueueOptions
    {
        public const string SectionName = "CommandQueue";

        public int PendingCommandExpiryMinutes { get; set; } = 10;

        /// <summary>
        /// Allows API requests to create new device commands. Kept separate from
        /// dispatch so telemetry-only environments can reject commands before
        /// they are persisted while leaving historical queue records untouched.
        /// </summary>
        public bool CommandCreationEnabled { get; set; } = false;
    }
}
