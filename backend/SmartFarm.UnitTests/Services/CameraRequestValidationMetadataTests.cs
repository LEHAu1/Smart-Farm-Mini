using System.ComponentModel.DataAnnotations;
using System.Reflection;
using SmartFarm.Application.DTOs.Camera;

namespace SmartFarm.UnitTests.Services;

public sealed class CameraRequestValidationMetadataTests
{
    [Theory]
    [InlineData(typeof(CameraCreateRequest))]
    [InlineData(typeof(CameraUpdateRequest))]
    public void ValidationAttributesAreAttachedToRecordConstructorParameters(Type requestType)
    {
        var parameters = requestType.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Single().GetParameters();

        Assert.Contains(parameters[0].GetCustomAttributes(), attribute => attribute is RequiredAttribute);
        Assert.Contains(parameters[0].GetCustomAttributes(), attribute => attribute is StringLengthAttribute);
        Assert.Contains(parameters[1].GetCustomAttributes(), attribute => attribute is RequiredAttribute);
        Assert.Contains(parameters[1].GetCustomAttributes(), attribute => attribute is StringLengthAttribute);
        Assert.Contains(parameters[1].GetCustomAttributes(), attribute => attribute is RegularExpressionAttribute);
    }
}
