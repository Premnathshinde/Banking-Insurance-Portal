using BankingInsurance.Api.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using BankingInsurance.Api.Models;
using BankingInsurance.Api.Services;


namespace BankingInsurance.Api.Controllers
{
   
    [Authorize]
    [ApiController]
    [Route("api/policy-review")]
    public sealed class PolicyReviewController : ControllerBase
    {
        private readonly PolicyReviewRepository _repository;
        private readonly ILogger<PolicyReviewController> _logger;
         private readonly PolicyValidationService _validationService;

        public PolicyReviewController(
            PolicyReviewRepository repository,
            ILogger<PolicyReviewController> logger,PolicyValidationService validationService)
        {
            _repository = repository;
            _logger = logger;
             _validationService = validationService;
        }

        // GET: api/policy-review/batches?pageNumber=1&pageSize=10
        [HttpGet("batches")]
        public async Task<IActionResult> GetBatches(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            try
            {
                string? uploadedBy = GetAuthenticatedUser();

                if (string.IsNullOrWhiteSpace(uploadedBy))
                    return Unauthorized(new
                    {
                        success = false,
                        message = "Authenticated user information is missing."
                    });

                var result = await _repository.GetMakerBatchesAsync(
                    uploadedBy,
                    pageNumber,
                    pageSize,
                    cancellationToken);

                return Ok(new
                {
                    success = true,
                    data = result
                });
            }
            catch (OperationCanceledException)
            {
                return StatusCode(499, new
                {
                    success = false,
                    message = "Request was cancelled."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving maker policy batches.");

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to retrieve policy import batches."
                });
            }
        }

        // GET: api/policy-review/batches/1001/staging?pageNumber=1&pageSize=10
        [HttpGet("batches/{batchId:long}/staging")]
        public async Task<IActionResult> GetStagingRecords(
            long batchId,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            if (batchId <= 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Invalid batch ID."
                });
            }

            try
            {
                string? uploadedBy = GetAuthenticatedUser();

                if (string.IsNullOrWhiteSpace(uploadedBy))
                    return Unauthorized(new
                    {
                        success = false,
                        message = "Authenticated user information is missing."
                    });

                var result = await _repository.GetMakerStagingAsync(
                    batchId,
                    uploadedBy,
                    pageNumber,
                    pageSize,
                    cancellationToken);

                if (result == null)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Policy import batch was not found."
                    });
                }

                return Ok(new
                {
                    success = true,
                    data = result
                });
            }
            catch (OperationCanceledException)
            {
                return StatusCode(499, new
                {
                    success = false,
                    message = "Request was cancelled."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving staging records for batch {BatchId}.",
                    batchId);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to retrieve policy staging records."
                });
            }
        }

        private string? GetAuthenticatedUser()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier)
                   ?? User.Identity?.Name;
        }

        // PUT: api/policy-review/batches/1001/staging/5001
[HttpPut("batches/{batchId:long}/staging/{stagingId:long}")]
public async Task<IActionResult> UpdateStagingRecord(
    long batchId,
    long stagingId,
    [FromBody] PolicyReviewUpdateRequest request,
    CancellationToken cancellationToken)
{
    if (batchId <= 0 || stagingId <= 0)
    {
        return BadRequest(new
        {
            success = false,
            message = "Invalid batch ID or staging ID."
        });
    }

    if (request == null)
    {
        return BadRequest(new
        {
            success = false,
            message = "Invalid policy review request."
        });
    }

    try
    {
        string? authenticatedUser =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.Identity?.Name;

        if (string.IsNullOrWhiteSpace(authenticatedUser))
        {
            return Unauthorized(new
            {
                success = false,
                message = "Authenticated user information is missing."
            });
        }

        var policy = new PolicyExtractedData
        {
            PolicyNumber = request.PolicyNumber,
            CustomerCode = request.CustomerCode,
            CustomerName = request.CustomerName,
            InsuranceCompany = request.InsuranceCompany,
            PolicyType = request.PolicyType,
            PolicyStartDate = request.PolicyStartDate,
            PolicyEndDate = request.PolicyEndDate,
            PremiumAmount = request.PremiumAmount,
            SumInsured = request.SumInsured,
            PolicyStatus = request.PolicyStatus
        };

        PolicyValidationResult validation =
            _validationService.Validate(policy);

        bool updated = await _repository.UpdateMakerStagingAsync(
            batchId,
            stagingId,
            authenticatedUser,
            authenticatedUser,
            policy,
            validation,
            cancellationToken);

        if (!updated)
        {
            return NotFound(new
            {
                success = false,
                message = "The staging record was not found, does not belong to your batch, or the batch is no longer editable."
            });
        }

        return Ok(new
        {
            success = true,
            message = validation.IsValid
                ? "Policy details updated and validated successfully."
                : "Policy details saved, but validation errors remain.",
            data = new
            {
                batchId,
                stagingId,
                validationStatus = validation.IsValid ? "Valid" : "Invalid",
                validationErrors = validation.Errors
            }
        });
    }
    catch (OperationCanceledException)
    {
        return StatusCode(499, new
        {
            success = false,
            message = "Request was cancelled."
        });
    }
    catch (Exception ex)
    {
        _logger.LogError(
            ex,
            "Error updating staging record {StagingId} in batch {BatchId}.",
            stagingId,
            batchId);

        return StatusCode(500, new
        {
            success = false,
            message = "Unable to update policy staging record."
        });
    }
}

// POST: api/policy-review/batches/1001/submit
[HttpPost("batches/{batchId:long}/submit")]
public async Task<IActionResult> SubmitBatch(
    long batchId,
    CancellationToken cancellationToken)
{
    if (batchId <= 0)
    {
        return BadRequest(new
        {
            success = false,
            message = "Invalid batch ID."
        });
    }

    try
    {
        string? submittedBy =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.Identity?.Name;

        if (string.IsNullOrWhiteSpace(submittedBy))
        {
            return Unauthorized(new
            {
                success = false,
                message = "Authenticated user information is missing."
            });
        }

        await _repository.SubmitBatchAsync(
            batchId,
            submittedBy,
            cancellationToken);

        return Ok(new
        {
            success = true,
            message = "Policy import batch submitted successfully for checker approval.",
            data = new
            {
                batchId,
                batchStatus = "Submitted",
                submittedBy,
                submittedOn = DateTime.UtcNow
            }
        });
    }
    catch (Microsoft.Data.SqlClient.SqlException ex)
    {
        _logger.LogWarning(
            ex,
            "Policy batch submission rejected. BatchId: {BatchId}",
            batchId);

        return Conflict(new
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
            message = "Request was cancelled."
        });
    }
    catch (Exception ex)
    {
        _logger.LogError(
            ex,
            "Error submitting policy batch {BatchId}.",
            batchId);

        return StatusCode(500, new
        {
            success = false,
            message = "Unable to submit policy import batch."
        });
    }
}
    }
}