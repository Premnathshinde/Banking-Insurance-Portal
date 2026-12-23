
using BankingInsurance.Api;
using BankingInsurance.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace BankingInsurance.Api.Controllers;

[ApiController]
[Route("api/customers")]
[Authorize]
public sealed class CustomersController : ControllerBase
{
    private readonly CustomerRecordRepository _repository;
    private readonly ILogger<CustomersController> _logger;

    public CustomersController(
        CustomerRecordRepository repository,
        ILogger<CustomersController> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    // GET: api/customers?search=&pageNumber=1&pageSize=10
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? search,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        // if (pageNumber < 1 || pageSize < 1 || pageSize > 10)
        // {
        //     return BadRequest(new
        //     {
        //         message = "Page number must be positive and page size must be between 1 and 10."
        //     });
        // }

        try
        {
            var result = await _repository.SearchPagedAsync(
                search, pageNumber, pageSize, cancellationToken);

            return Ok(result);
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Failed to search customer records.");

            return Problem(
                title: "Unable to retrieve customer records.",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // GET: api/customers/1
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid customer ID."
            });
        }

        try
        {
            var customer = await _repository.GetByIdAsync(
                id, cancellationToken);

            return customer is null
                ? NotFound(new { message = "Customer not found." })
                : Ok(customer);
        }
        catch (SqlException ex)
        {
            _logger.LogError(
                ex, "Failed to retrieve customer {CustomerId}.", id);

            return Problem(
                title: "Unable to retrieve customer.",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // POST: api/customers
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CustomerSaveRequest request,
        CancellationToken cancellationToken)
    {
        var validation = Validate(request);

        if (validation is not null)
        {
            return BadRequest(new { message = validation });
        }

        try
        {
            var created = await _repository.InsertAsync(
                request, cancellationToken);

            if (created is null)
            {
                return Problem(
                    title: "Customer was not created.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            return CreatedAtAction(
                nameof(GetById),
                new { id = created.CustomerId },
                created);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new
            {
                message = "That customer code already exists."
            });
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "Failed to create customer.");

            return Problem(
                title: "Unable to create customer.",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // PUT: api/customers/1
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] CustomerSaveRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid customer ID."
            });
        }

        var validation = Validate(request);

        if (validation is not null)
        {
            return BadRequest(new { message = validation });
        }

        try
        {
            var updated = await _repository.UpdateAsync(
                id, request, cancellationToken);

            return updated is null
                ? NotFound(new { message = "Customer not found." })
                : Ok(updated);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return Conflict(new
            {
                message = "That customer code is already assigned to another record."
            });
        }
        catch (SqlException ex)
        {
            _logger.LogError(
                ex, "Failed to update customer {CustomerId}.", id);

            return Problem(
                title: "Unable to update customer.",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    // DELETE: api/customers/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid customer ID."
            });
        }

        try
        {
            bool deleted = await _repository.DeleteAsync(
                id, cancellationToken);

            return deleted
                ? NoContent()
                : NotFound(new { message = "Customer not found." });
        }
        catch (SqlException ex)
        {
            _logger.LogError(
                ex, "Failed to delete customer {CustomerId}.", id);

            return Problem(
                title: "Unable to delete customer.",
                statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static string? Validate(CustomerSaveRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerCode))
            return "Customer code is required.";

        if (request.CustomerCode.Trim().Length > 30)
            return "Customer code cannot exceed 30 characters.";

        if (string.IsNullOrWhiteSpace(request.FullName))
            return "Full name is required.";

        if (request.FullName.Trim().Length > 150)
            return "Full name cannot exceed 150 characters.";

        if (request.Email?.Length > 254)
            return "Email cannot exceed 254 characters.";

        if (request.Phone?.Length > 20)
            return "Phone cannot exceed 20 characters.";

        if (request.Address?.Length > 500)
            return "Address cannot exceed 500 characters.";

        return null;
    }
}
