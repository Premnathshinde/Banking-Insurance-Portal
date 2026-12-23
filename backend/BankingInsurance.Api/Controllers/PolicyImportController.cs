using BankingInsurance.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace BankingInsurance.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/policy-import")]
    public sealed class PolicyImportController : ControllerBase
    {
        private readonly PolicyImportProcessingService _processingService;
        private readonly ILogger<PolicyImportController> _logger;

        public PolicyImportController(
            PolicyImportProcessingService processingService,
            ILogger<PolicyImportController> logger)
        {
            _processingService = processingService;
            _logger = logger;
        }

        [HttpPost("upload")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(100 * 1024 * 1024)]
        public async Task<IActionResult> Upload(
            [FromForm] List<IFormFile> files,
            CancellationToken cancellationToken)
        {
            try
            {
                string? uploadedBy =
                    User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.Identity?.Name;

                if (string.IsNullOrWhiteSpace(uploadedBy))
                {
                    return Unauthorized(new
                    {
                        success = false,
                        message = "Authenticated user information is missing."
                    });
                }

                var result = await _processingService.ProcessFilesAsync(
                    files,
                    uploadedBy,
                    cancellationToken);

                return Ok(new
                {
                    success = true,
                    message = "Policy documents uploaded and processed.",
                    data = result
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            catch (UnauthorizedAccessException ex)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            catch (OperationCanceledException)
            {
                return StatusCode(499, new
                {
                    success = false,
                    message = "The upload request was cancelled."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Policy import upload failed.");

                return StatusCode(500, new
                {
                    success = false,
                    message = "An error occurred while processing the policy import."
                });
            }
        }
    }
}