namespace SmartFarm.Application.PlantDoctor;

/// <summary>
/// Public release features default to disabled. Enable only in a controlled local
/// evaluation after the corresponding evidence and release gates pass.
/// </summary>
public sealed class PlantDoctorReleaseOptions
{
    public const string SectionName = "PlantDoctor:Release";

    public bool EnableImageAssessment { get; set; }
    public bool EnableChat { get; set; }
}
