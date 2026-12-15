using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using ScanPay.DataModel.Model;
using ScanPay.Processor.Model;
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

namespace ScanPay.Lambda.SetDefaultPaymentSource
{

    public class Function : BaseLambdaClient
    {
        private const string OperationName = "SetDefaultPaymentSource::FunctionHandler";

        public async Task<object> FunctionHandler(JObject request, ILambdaContext context)
        {
            return await ProxyExecApiAsync<SetDefaultPaymentSourceRequest, object>(
                context: context,
                operation: OperationName,
                request: request,
                action: async normalizedRequest =>
                {
                    if (FormatValue.EmptyValue(normalizedRequest.AccountID))
                    {
                        throw ResponseStatusFactory.BadRequest($"Account ID is required.");
                    }

                    WalletPaymentSource defaultPaymentSource = normalizedRequest.DefaultPaymentSource;
                    if (FormatValue.NotNull(defaultPaymentSource))
                    {
                        // check if there source exists
                        GetWalletContent getWalletContent = new GetWalletContent()
                        {
                            GetBankAccounts = true,
                            GetChargeCards = true
                        };

                        MyWallet wallet = await WalletOperation.GetWalletAsync(normalizedRequest.AccountID, getWalletContent, context);

                        // is it a card?
                        CardToken cardToken = wallet.ChargeCards.Find(item => FormatValue.IsEqual(item.CardID, defaultPaymentSource.PaymentSourceID));

                        // is it a bank account ?
                        BankToken bankToken = wallet.BankAccounts.Find(item => FormatValue.IsEqual(item.BankID, defaultPaymentSource.PaymentSourceID));

                        if (FormatValue.IsNull(cardToken) && FormatValue.IsNull(bankToken))
                        {
                            throw ResponseStatusFactory.BadRequest($"The targeted default payment source is not in the wallet!");
                        }
                    }

                    await WalletOperation.SetDefaultPaymentSourceAsync(normalizedRequest.AccountID, defaultPaymentSource, context);
                    return LambdaResponseFactory.Success<LambdaResponse>();
                },
                correlationID: GetCorrelationID(request, context),
                serviceName: "WalletAPI",
                dataFactory: () => new Dictionary<string, string>
                {
                    ["component"] = "SetDefaultPayment",
                    ["lambda_request_id"] = context?.AwsRequestId ?? "",
                    ["operation"] = OperationName,
                });
        }
    }
}
