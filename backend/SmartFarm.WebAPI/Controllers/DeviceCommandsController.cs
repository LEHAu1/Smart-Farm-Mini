using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Domain.Enums;
using SmartFarm.Application.DTOs.DeviceCommand;

namespace SmartFarm.WebAPI.Controllers
{
    [ApiController]
    [Authorize]
    public class DeviceCommandsController(IDeviceCommandService commands, IDeviceService devices) : ControllerBase
    {
        [HttpPost("api/devices/{deviceId:guid}/commands")]
        public async Task<ActionResult<DeviceCommandDto>> Create(
            Guid deviceId, [FromBody] ManualDeviceCommandRequest request, CancellationToken cancellationToken)
        {
            if (request is null)
                return BadRequest(new { code = "INVALID_REQUEST", error = "Request body is required." });
            if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return Unauthorized();

            var device = await devices.GetByIdAsync(deviceId, cancellationToken);
            if (device is null || (!User.IsInRole("Admin") && device.OwnerId != userId))
                return NotFound();

            var action = request?.Action?.Trim();
            if (action is not null && (action.Equals("START_PUMP", StringComparison.OrdinalIgnoreCase)
                || action.Equals("STOP_PUMP", StringComparison.OrdinalIgnoreCase)
                || action.Equals("PUMP_ON", StringComparison.OrdinalIgnoreCase)
                || action.Equals("PUMP_OFF", StringComparison.OrdinalIgnoreCase)
                || action.Equals("EMERGENCY_STOP", StringComparison.OrdinalIgnoreCase)))
                return Conflict(new { code = "MANUAL_IRRIGATION_ENDPOINT_REQUIRED", error = "Pump actions must use the bounded irrigation API; generic command creation is not permitted for actuators." });

            var command = await commands.CreateCommandAsync(new CreateDeviceCommandRequest
            {
                DeviceId = deviceId,
                Action = request!.Action,
                Payload = request.Payload
            }, cancellationToken);

            return StatusCode(StatusCodes.Status201Created, command);
        }

        [HttpGet("api/devices/{deviceId:guid}/commands")]
        public async Task<ActionResult<PageResult<DeviceCommandDto>>> GetByDevice(
            Guid deviceId,
            [FromQuery] CommandStatus? status,
            [FromQuery, Range(1, int.MaxValue)] int pageIndex = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return Unauthorized();

            var device = await devices.GetByIdAsync(deviceId, cancellationToken);
            if (device is null || (!User.IsInRole("Admin") && device.OwnerId != userId))
                return NotFound();

            return await GetPageAsync(userId, deviceId, status, pageIndex, pageSize, cancellationToken);
        }

        [HttpGet("api/commands")]
        public async Task<ActionResult<PageResult<DeviceCommandDto>>> GetAll(
            [FromQuery] CommandStatus? status,
            [FromQuery, Range(1, int.MaxValue)] int pageIndex = 1,
            [FromQuery, Range(1, 100)] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return Unauthorized();

            return await GetPageAsync(userId, null, status, pageIndex, pageSize, cancellationToken);
        }

        [HttpGet("api/commands/{commandId:guid}")]
        [ProducesResponseType(typeof(DeviceCommandDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<DeviceCommandDto>> GetById(
            Guid commandId,
            CancellationToken cancellationToken = default)
        {
            if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                return Unauthorized();

            var command = await commands.GetByIdAsync(commandId, cancellationToken);
            if (command is null)
                return NotFound(new { message = $"Không tìm thấy lệnh điều khiển với ID '{commandId}'." });

            var device = await devices.GetByIdAsync(command.DeviceId, cancellationToken);
            if (device is null || (!User.IsInRole("Admin") && device.OwnerId != userId))
                return NotFound(new { message = $"Không tìm thấy lệnh điều khiển với ID '{commandId}'." });

            return Ok(command);
        }

        private async Task<ActionResult<PageResult<DeviceCommandDto>>> GetPageAsync(
            Guid userId, Guid? deviceId, CommandStatus? status, int pageIndex, int pageSize, CancellationToken cancellationToken)
        {
            Guid? ownerId = User.IsInRole("Admin") ? null : userId;
            var pagination = new PaginationParams { PageIndex = pageIndex, PageSize = pageSize };
            return Ok(await commands.GetPagedAsync(ownerId, deviceId, status, pagination, cancellationToken));
        }
    }
}
