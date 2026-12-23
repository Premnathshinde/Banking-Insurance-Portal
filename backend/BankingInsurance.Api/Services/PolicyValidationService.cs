
using BankingInsurance.Api.Models;

namespace BankingInsurance.Api.Services;

public sealed class PolicyValidationService
{
    public PolicyValidationResult Validate(
        PolicyExtractedData policy)
    {
        var result = new PolicyValidationResult();

        if (string.IsNullOrWhiteSpace(policy.PolicyNumber))
            result.Errors.Add("Policy number is required.");
        else if (policy.PolicyNumber.Trim().Length > 50)
            result.Errors.Add(
                "Policy number cannot exceed 50 characters.");

        if (string.IsNullOrWhiteSpace(policy.CustomerCode))
            result.Errors.Add("Customer code is required.");
        else if (policy.CustomerCode.Trim().Length > 30)
            result.Errors.Add(
                "Customer code cannot exceed 30 characters.");

        if (string.IsNullOrWhiteSpace(policy.CustomerName))
            result.Errors.Add("Customer name is required.");
        else if (policy.CustomerName.Trim().Length > 150)
            result.Errors.Add(
                "Customer name cannot exceed 150 characters.");

        if (string.IsNullOrWhiteSpace(policy.InsuranceCompany))
            result.Errors.Add("Insurance company is required.");
        else if (policy.InsuranceCompany.Trim().Length > 150)
            result.Errors.Add(
                "Insurance company cannot exceed 150 characters.");

        if (string.IsNullOrWhiteSpace(policy.PolicyType))
            result.Errors.Add("Policy type is required.");
        else if (policy.PolicyType.Trim().Length > 100)
            result.Errors.Add(
                "Policy type cannot exceed 100 characters.");

        if (!policy.PolicyStartDate.HasValue)
            result.Errors.Add("Policy start date is missing or invalid.");

        if (!policy.PolicyEndDate.HasValue)
            result.Errors.Add("Policy end date is missing or invalid.");

        if (policy.PolicyStartDate.HasValue &&
            policy.PolicyEndDate.HasValue &&
            policy.PolicyEndDate.Value.Date <
            policy.PolicyStartDate.Value.Date)
        {
            result.Errors.Add(
                "Policy end date cannot be earlier than start date.");
        }

        if (!policy.PremiumAmount.HasValue)
            result.Errors.Add("Premium amount is missing or invalid.");
        else if (policy.PremiumAmount.Value < 0)
            result.Errors.Add("Premium amount cannot be negative.");

        if (!policy.SumInsured.HasValue)
            result.Errors.Add("Sum insured is missing or invalid.");
        else if (policy.SumInsured.Value <= 0)
            result.Errors.Add("Sum insured must be greater than zero.");

        if (string.IsNullOrWhiteSpace(policy.PolicyStatus))
            result.Errors.Add("Policy status is required.");
        else if (policy.PolicyStatus.Trim().Length > 30)
            result.Errors.Add(
                "Policy status cannot exceed 30 characters.");

        return result;
    }
}
