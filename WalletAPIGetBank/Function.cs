using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using ScanPay.Processor.Model;
using ScanPay.Utility.Model;
using ScanPay.DataModel.Model;

using ScanPay.Utility.Model.AWS;
 
using ScanPay.Wallet.Model;
using ScanPay.Wallet.WalletServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

// Assembly attribute to enable the Lambda function's JSON input to be converted into a .NET class.
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.Json.JsonSerializer))]

namespace ScanPay.Lambda.GetBankAccount
{
    public class Function : BaseLambdaClient
    {
        private const string OperationName = "GetBankAccount::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<GetBankRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    if (FormatValue.EmptyValue(normalizedRequest.AccountID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Account ID is required.");
                    }

                    return await WalletOperation.GetBankTokenAsync(normalizedRequest.AccountID, normalizedRequest.BankID, context);
                },
                correlationID: GetCorrelationID(request, context),
                accountID: "",
                serviceName: "WalletAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "GetBankAccount",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
