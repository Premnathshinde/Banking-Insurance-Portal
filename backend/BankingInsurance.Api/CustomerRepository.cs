
using System.Data;
using BankingInsurance.Api.Models;
using Microsoft.Data.SqlClient;

namespace BankingInsurance.Api;

public sealed class CustomerRecordRepository
{
    private readonly IConfiguration _configuration;

    public CustomerRecordRepository(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    private SqlConnection CreateConnection()
    {
        var connectionString =
            _configuration.GetConnectionString("BankInsuranceDb");

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Connection string 'BankInsuranceDb' is missing.");

        return new SqlConnection(connectionString);
    }

    public async Task<CustomerEntityPage> SearchPagedAsync(
        string? search,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var result = new CustomerEntityPage
        {
            PageNumber = Math.Max(pageNumber, 1),
            PageSize = Math.Clamp(pageSize, 1, 10)
        };


        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            "dbo.usp_CustomerRecord_SearchPaged", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add("@Search", SqlDbType.NVarChar, 150).Value =
            string.IsNullOrWhiteSpace(search)
                ? DBNull.Value
                : search.Trim();

        command.Parameters.Add("@PageNumber", SqlDbType.Int).Value =
            result.PageNumber;

        command.Parameters.Add("@PageSize", SqlDbType.Int).Value =
            result.PageSize;

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
            result.Items.Add(MapCustomer(reader));

        if (await reader.NextResultAsync(cancellationToken) &&
            await reader.ReadAsync(cancellationToken))
        {
            result.TotalCount = checked((int)reader.GetInt64(
                reader.GetOrdinal("TotalCount")));
        }

        return result;
    }

    public async Task<CustomerEntity?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            "dbo.usp_CustomerRecord_GetById", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add("@CustomerId", SqlDbType.Int).Value = id;

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken)
            ? MapCustomer(reader)
            : null;
    }

    public async Task<CustomerEntity?> InsertAsync(
        CustomerSaveRequest request,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            "dbo.usp_CustomerRecord_Insert", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        AddRequestParameters(command, request);

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken)
            ? MapCustomer(reader)
            : null;
    }

    public async Task<CustomerEntity?> UpdateAsync(
        int id,
        CustomerSaveRequest request,
        CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            "dbo.usp_CustomerRecord_Update", connection)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add("@CustomerId", SqlDbType.Int).Value = id;
        AddRequestParameters(command, request);

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        return await reader.ReadAsync(cancellationToken)
            ? MapCustomer(reader)
            : null;
    }


public async Task<bool> DeleteAsync(
    int id,
    CancellationToken cancellationToken)
{
    await using var connection = CreateConnection();
    await connection.OpenAsync(cancellationToken);

    await using var command = new SqlCommand(
        "dbo.usp_CustomerRecord_Delete", connection)
    {
        CommandType = CommandType.StoredProcedure
    };

    command.Parameters.Add("@CustomerId", SqlDbType.Int).Value = id;

    var result = await command.ExecuteScalarAsync(cancellationToken);

    return result is not null
        && result != DBNull.Value
        && Convert.ToInt32(result) == 1;
}


    private static void AddRequestParameters(
        SqlCommand command,
        CustomerSaveRequest request)
    {
        command.Parameters.Add("@CustomerCode", SqlDbType.NVarChar, 30)
            .Value = request.CustomerCode.Trim();

        command.Parameters.Add("@FullName", SqlDbType.NVarChar, 150)
            .Value = request.FullName.Trim();

        command.Parameters.Add("@Email", SqlDbType.NVarChar, 254)
            .Value = DbValue(request.Email);

        command.Parameters.Add("@Phone", SqlDbType.NVarChar, 20)
            .Value = DbValue(request.Phone);

        command.Parameters.Add("@Address", SqlDbType.NVarChar, 500)
            .Value = DbValue(request.Address);

        command.Parameters.Add("@IsActive", SqlDbType.Bit)
            .Value = request.IsActive;
    }

    private static object DbValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static CustomerEntity MapCustomer(SqlDataReader reader)
    {
        return new CustomerEntity
        {
            CustomerId = reader.GetInt32(reader.GetOrdinal("CustomerId")),
            CustomerCode = reader.GetString(reader.GetOrdinal("CustomerCode")),
            FullName = reader.GetString(reader.GetOrdinal("FullName")),
            Email = ReadNullableString(reader, "Email"),
            Phone = ReadNullableString(reader, "Phone"),
            Address = ReadNullableString(reader, "Address"),
            IsActive = reader.GetBoolean(reader.GetOrdinal("IsActive")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
            UpdatedAt = reader.IsDBNull(reader.GetOrdinal("UpdatedAt"))
                ? null
                : reader.GetDateTime(reader.GetOrdinal("UpdatedAt"))
        };
    }

    private static string? ReadNullableString(
        SqlDataReader reader,
        string column)
    {
        int ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }
}
