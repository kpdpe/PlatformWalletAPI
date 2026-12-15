using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core;
using Microsoft.AspNetCore.Identity.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ScanPay.DataModel.Model;
using ScanPay.Queue.Model;
 
using ScanPay.Utility.Model;
using ScanPay.Wallet.Model;
using ScanPay.Wallet.WalletServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.RemoveBankAccount
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "RemoveBankAccount::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<RemoveBankAccountRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    if (FormatValue.EmptyValue(normalizedRequest.AccountID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Account ID is required.");
                    }
                    await WalletOperation.RemoveBankAccountAsync(normalizedRequest.AccountID, normalizedRequest.BankAccountID, context);

                    if (FormatValue.NotNull(normalizedRequest.DefaultPaymentSource))
                    {
                        await WalletOperation.SetDefaultPaymentSourceAsync(normalizedRequest.AccountID, normalizedRequest.DefaultPaymentSource, context);
                    }

                    return LambdaResponseFactory.Success<LambdaResponse>();
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "WalletAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "RemoveBankAccount",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
