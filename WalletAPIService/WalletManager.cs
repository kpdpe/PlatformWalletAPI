using Amazon.DynamoDBv2.Model;
using Amazon.Lambda.Core;
using Amazon.Lambda.Model;
using Newtonsoft.Json;
using ScanPay.Account.Model;
using ScanPay.DataModel.Model;
using ScanPay.File.Model;
using ScanPay.Processor;
using ScanPay.Processor.ACHProcessor;
using ScanPay.Processor.Model;
using ScanPay.ProcessorFactory;
using ScanPay.Utility.Model;
using ScanPay.Wallet.Model;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ScanPay.Wallet.WalletServices
{
    public class WalletManager : BaseLambdaClass
    {
        protected string _accountID = DefaultValue.EMPTY_STRING;

        public WalletManager(string accountID, ILambdaContext context)
         : base(context)
        {
            _accountID = accountID;
        }

        protected async Task<WalletDb> GetWalletDbAsync(string walletID)
        {
            WalletDb item = null;
            try
            {
                item = await DbCRUD<WalletDb>.ReadAsync(walletID, _context);
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"Wallet::GetWalletDb", ex, _context);
                throw;
            }

            return item;
        }


#if false
        public async Task<BankToken> GetBankAccountAsync(string accountID, string bankID)
        {
            BankToken bank = null;
            try
            {
                BankAccountDb item = await DbCRUD<BankAccountDb>.ReadAsync(bankID, _context);
                bank = new BankToken()
                {
                    AccountType = item.BankAccountType.ToUpper(),
                    BankID = item.BankID,
                    LastFourDigits = item.LastFourDigits,
                    Name = item.BankName.ToUpper(),
                    Processor = item.ProcessorName,
                    ClientSecret = item.ClientSecret,
                    MicroDepositVerifyType = item.MicroDepositVerifyType,
                    StatusState = item.StatusState.ToUpper(),
                    PaymentMethodID = item.PaymentMethodID
                };
            }
            catch (Exception ex)
            {
                LogError("Wallet::GetBankAccount", ex.Message);
            }
            return bank;
        }

        public async Task<CardToken> GetCardAsync(string accountID, string cardID)
        {
            CardToken card = null;
            try
            {
                CardDb item = await DbCRUD<CardDb>.ReadAsync(cardID, _context);
                card = new CardToken()
                {
                    CardID = item.CardID,
                    LastFourDigits = item.LastFourDigits,
                    Processor = item.ProcessorName,
                    PaymentMethodID = item.PaymentMethodID,
                    StatusState = item.StatusState.ToUpper(),
                    ClientSecret = item.ClientSecret,
                    Brand = item.CardBrand.ToUpper(),
                    ExpirationMonth = item.ExpirationMonth,
                    ExpirationYear = item.ExpirationYear,
                    Type = item.CardType.ToUpper()
                };
            }
            catch (Exception ex)
            {
                LogError("Wallet::GetCard", ex.Message);
            }

            return card;
        }
#endif


        public async Task<MyWallet> GetWalletAsync(string accountID, GetWalletContent walletContent)
        {
            MyWallet wallet = null;
            try
            {
                wallet = await WalletOperation.GetWalletAsync(accountID, walletContent, _context);
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"WalletManager::GetWallet", ex, _context);
                throw;
            }
            return wallet;
        }

        public async Task<MyWallet> GetWalletAsync(GetWalletRequest request)
        {
            MyWallet wallet = null;
            try
            {
                wallet = await WalletOperation.GetWalletAsync(request, _context);
                if (FormatValue.NotNull(wallet)) 
                {
                    // check pending ach
                    List<BankToken> bankTokens = wallet.BankAccounts;
                    foreach (BankToken bankToken in bankTokens) 
                    {
                        if(TransactionStatus.StringToStatus(bankToken.StatusState) == TransactionStatus.Status.Pending)
                        {
                            // check if expired
                            IACHProcessor processor = ServiceFactory.GetACHService(bankToken.Processor, _context);
                            await processor.CheckPaymentIntentStatusAsync(bankToken.BankID, PaymentMethods.MethodToString(PaymentMethods.Method.Ach), bankToken.ClientSecret);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"WalletManager::GetWallet", ex, _context);
                throw;
            }

            return wallet;
        }



        protected async Task<string> WalletAlreadyExistsForAccountAsync(string accountID)
        {
            string walletID = "";
            try
            {
                var attrValues = new Dictionary<string, AttributeValue>()
                {
                    { ":v_AccountID", new AttributeValue(accountID) }
                };

                QueryRequest request = new QueryRequest()
                {
                    TableName = TableName.MY_WALLET,
                    IndexName = "AccountID-index",
                    KeyConditionExpression = "AccountID = :v_AccountID",
                    ExpressionAttributeValues = attrValues
                };

                IAsyncEnumerable<WalletDb> wallets = DbCRUD<WalletDb>.QueryAsync(request, _context);
                if (FormatValue.NotNull(wallets))
                {
                    await foreach (WalletDb wallet in wallets)
                    {
                        walletID = wallet.WalletID;
                        break;
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"WalletManager::WalletAlreadyExistsForAccount", ex, _context);
                throw;
            }

            return walletID;
        }

        public async Task<string> CreateWalletAsync(string accountID, string currencyCode)
        {
            string walletID = "";

            try
            {
                if (await BaseAccount.ExistsAsync(accountID, _context))
                {
                    // only create if it does already have a wallet. 
                    walletID = await WalletAlreadyExistsForAccountAsync(accountID);
                    if (FormatValue.EmptyValue(walletID))
                    {
                        walletID = FormatValue.NewID();

                        WalletDb item = new WalletDb()
                        {
                            WalletID = walletID,
                            CreateDate = DefaultValue.UtcNow(),
                            AccountID = accountID,
                            LastUpdate = DefaultValue.UtcNow()
                        };

                        await DbCRUD<WalletDb>.CreateAsync(item, _context);
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"WalletManager::CreateWallet", ex, _context);
                throw;
            }

            return walletID;
        }

#if false
        public async Task<List<CardToken>> GetCardsAsync(string walletID)
        {
            List<CardToken> cardTokens = new List<CardToken>();

            try
            {
                var attrValues = new Dictionary<string, AttributeValue>();
                attrValues.Add(":v_WalletID", new AttributeValue(walletID));

                QueryRequest request = new QueryRequest()
                {
                    TableName = "Card",
                    IndexName = "WalletID-index",
                    KeyConditionExpression = "WalletID = :v_WalletID",
                    ExpressionAttributeValues = attrValues
                };

                IAsyncEnumerable<CardDb> cards = DbCRUD<CardDb>.QueryAsync(request, _context);
                if (FormatValue.NotNull(cards))
                {
                    await foreach(CardDb card in cards)
                    {
                        if (FormatValue.NotNull(card))
                        {
                            CardToken cardToken = await GetCardAsync(card.AccountID, card.CardID);
                            cardTokens.Add(cardToken);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("WalletManager::GetCards", ex.Message);
            }

            return cardTokens;
        }
#endif

        protected async Task<double> GetAccountBalanceAsync(string accessToken, string bankToken)
        {
            await Task.FromResult(0);

            decimal balance = 0;
            try
            {
#if false
                PlaidClient plaidClient = new PlaidClient(_context);
                balance = await plaidClient.GetAccountBalanceAsync(accessToken, bankToken);
#endif
            }
            catch
            {
             
                balance = 0;
            }
            return decimal.ToDouble(balance);
        }

#if false
        public async Task<List<BankToken>> GetBanksAsync(string walletID)
        {
            List<BankToken> bankTokens = new List<BankToken>();

            try
            {
                var attrValues = new Dictionary<string, AttributeValue>();
                attrValues.Add(":v_WalletID", new AttributeValue(walletID));

                QueryRequest request = new QueryRequest()
                {
                    TableName = "Bank",
                    IndexName = "WalletID-index",
                    KeyConditionExpression = "WalletID = :v_WalletID",
                    ExpressionAttributeValues = attrValues
                };

                IAsyncEnumerable<BankAccountDb> banks = DbCRUD<BankAccountDb>.QueryAsync(request, _context);
                if (FormatValue.NotNull(banks))
                {
                    await foreach (BankAccountDb bank in banks)
                    {
                        if (FormatValue.NotNull(bank))
                        {
                            BankToken bankToken = await GetBankAccountAsync(bank.AccountID, bank.BankID);
                            bankTokens.Add(bankToken);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("WalletManager::GetBanks", ex.Message);
            }

            return bankTokens;
        }

        protected string GetCardBrand(string number)
        {
            ChargeCard card = new ChargeCard(number);
            return card.GetCardType();
        }


        public async Task<CardDb> GetCardDbAsync(string cardID)
        {
            CardDb item = null;

            try
            {
                item = await DbCRUD<CardDb>.ReadAsync(cardID, _context);
            }
            catch (Exception ex)
            {
                LogError("WalletManager::GetWalletIDFromCard", ex.Message);
            }

            return item;
        }

        public async Task<BankAccountDb> GetBankDbAsync(string bankID)
        {
            BankAccountDb item = null;

            try
            {
                item = await DbCRUD<BankAccountDb>.ReadAsync(bankID, _context);
            }
            catch (Exception ex)
            {
                LogError("WalletManager::GetBankDb", ex.Message);
            }

            return item;
        }
#endif

        protected async Task<AddACHResponse> ProcessorAddACHAsync(AddACHRequest requestAddACH)
        {
            AddACHResponse responseAddACH = null;
            try
            {
                InvokeResponse response = await InvokeAsync("scanpay_processor_add_ach", JsonConvert.SerializeObject(requestAddACH),_context);
                if (FormatValue.NotNull(response))
                {
                    string addACH = MemoryStreamToString(response.Payload);
                    responseAddACH = JsonConvert.DeserializeObject<AddACHResponse>(addACH);
                    await WalletOperation.RefreshWalletCacheAsync(_accountID, _context, false);
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"WalletManager::AddACH", ex, _context);
                throw;
            }

            return responseAddACH;
        }

        protected async Task<AddCardResponse> ProcessorAddCardAsync(AddCardRequest requestAddCard)
        {
            AddCardResponse responseAddCard = null;
            try
            {
                InvokeResponse response = await InvokeAsync("scanpay_processor_add_card", JsonConvert.SerializeObject(requestAddCard),_context);
                if (FormatValue.NotNull(response))
                {
                    string addCard = MemoryStreamToString(response.Payload);
                    if (FormatValue.NotEmptyValue(addCard))
                    {
                        responseAddCard = JsonConvert.DeserializeObject<AddCardResponse>(addCard);
                    }

                    await WalletOperation.RefreshWalletCacheAsync(_accountID, _context, false);
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"WalletManager::AddCard", ex, _context);
                throw;
            }

            return responseAddCard;
        }

#if false
        public async Task<string> GetCardLookupAsync()
        {
            string lookupUrl = "";
            try
            {
                CloudServicesSettings cloudSettings = await AppConfigSettings.GetCloudServicesSettingsAsync(_context);
                if (FormatValue.NotNull(cloudSettings))
                {

                    CardLookupSettings lookupSettings = cloudSettings.CardLookupSettings;
                    if (FormatValue.NotNull(lookupSettings))
                    {
                        List<DataModel.Model.Processor> processors = lookupSettings.Processors;
                        if (FormatValue.NotNull(processors))
                        {
                            if (processors.Count > 0)
                            {
                                lookupUrl = processors[0].BaseUrl;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("WalletManager::GetCardLookupAsync", ex.Message);
            }

            return lookupUrl;
        }

        protected async Task<CardInfo> GetCardInfoAsync(string number)
        {
            CardInfo info = null;

            try
            {
                string url = await GetCardLookupAsync();
                string lookupUrl = string.Format(url, number);

                BincodesApi api = new BincodesApi(lookupUrl);
                string result = await api.InvokeGetAsync();

                if (FormatValue.NotEmptyValue(result))
                {
                    info = JsonConvert.DeserializeObject<CardInfo>(result);
                }
            }
            catch (Exception ex)
            {
                LogError("WalletManager::GetCardInfo", ex.Message);
            }

            return info;
        }
#endif


        protected async Task UploadCardImageAsync(string cardID, string base64Image)
        {
            try
            {
                if (!FormatValue.EmptyValue(cardID) && !FormatValue.EmptyValue(base64Image))
                {
                    UploadImageRequest request = new UploadImageRequest()
                    {
                        AccountID = _accountID,
                        TypeID = cardID,
                        Type = ImageType.TypeToString(ImageType.Type.Card),
                        Image = base64Image
                    };

                    InvokeResponse response = await InvokeAsync("scanpay_upload_card_image", JsonConvert.SerializeObject(request),_context);
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"WalletManager::UploadCardImageAsync", ex, _context);
                throw;
            }
        }

#if false
        protected async Task<bool> IsCardInWalletAsync(string walletID, string cardID)
        {
            bool cardInWallet = false;

            try
            {
                List<CardToken> cardTokens = await GetCardsAsync(walletID);
                foreach (CardToken cardToken in cardTokens)
                {
                    if (FormatValue.IsEqual(cardToken.CardID, cardID))
                    {
                        cardInWallet = true;
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("WalletManager::IsCardInWallet", ex.Message);
            }

            return cardInWallet;
        }

        public async Task<AddCardResponse> AddCardAsync(AddChargeCardRequest info)
        {
            AddCardResponse cardResponse = null;
            try
            {
#if false
                CardInfo cardInfo = await GetCardInfoAsync(info.Number);

                if (FormatValue.IsNull(cardInfo))
                {
                    throw new Exception("No card found with the information provided.");
                }

                if (!cardInfo.Valid)
                {
                    throw new Exception("Information provided does not match to a valid card.");
                }

                string type = cardInfo.Type;
#endif

                string walletID = await WalletOperation.GetWalletIDAsync(info.AccountID, _context);
                if (info.ExpirationYear < 100)
                {
                    info.ExpirationYear += 2000;
                }

                Processor.Model.AddCardRequest cardRequest = new Processor.Model.AddCardRequest()
                {
                    CVV = info.CVV,
                    Email = info.Email,
                    ExpirationMonth = info.ExpirationMonth,
                    ExpirationYear = info.ExpirationYear,
                    Name = info.Name,
                    Number = info.Number,
                    Zip = info.Zip,
                    AccountID = info.AccountID,
                    RedactedCardNumber = info.RedactedCardNumber
                };

                cardResponse = await ProcessorAddCardAsync(cardRequest);
                if (FormatValue.IsNull(cardResponse))
                {
                    throw new Exception("Error processor add card.");
                }

                if (!await IsCardInWalletAsync(walletID, cardResponse.CardID))
                {
                    string cardID = FormatValue.NewID();
                    if (FormatValue.NotEmptyValue(info.CardImage))
                    {
                        await UploadCardImageAsync(cardID, info.CardImage);
                    }

                    CardDb item = new CardDb()
                    {
                        CardID = cardID,
                        AccountID = info.AccountID,
                        CreateDate = DefaultValue.UtcNow(),
                        ExpirationMonth = info.ExpirationMonth,
                        ExpirationYear = info.ExpirationYear,
                        WalletID = walletID,
                        Token = cardResponse.CardID,
                        ProcessorName = cardResponse.ProcessorName,
                        ProcessorID = cardResponse.ProcessorID,
                        LastFourDigits = FormatValue.LastCharacters(info.Number, 4),
                        CardBrand = GetCardBrand(info.Number),
                        CardType = "",
                        RedactedCardNumber = info.RedactedCardNumber,
                        AppName = GetAliasApp(_context),
                        Runway = GetAlias(_context)
                    };

                    await DbCRUD<CardDb>.CreateAsync(item, _context);
                }

                await WalletOperation.RefreshWalletCacheAsync(_accountID, _context, false);
            }
            catch (Exception ex)
            {
                LogError("Wallet::AddCard", ex.Message);
            }

            return cardResponse;
        }

        protected async Task RemoveCardAsync(RemoveCardRequest requestRemoveCard)
        {
            try
            {
                InvokeResponse response = await InvokeAsync("scanpay_processor_remove_card", JsonConvert.SerializeObject(requestRemoveCard),_context);
                if (FormatValue.NotNull(response)) 
                {
                    await WalletOperation.RefreshWalletCacheAsync(_accountID, _context, false);
                }
            }
            catch (Exception ex)
            {
                LogError("WalletManager::RemoveRemoveCard", ex.Message);
            }
        }

        public async Task RemoveCardAsync(string cardID)
        {
            try
            {
                // If card is default -- initialize to "not_set"
                CardDb cardDb = await GetCardDbAsync(cardID);
                string walletID = cardDb.WalletID;
                WalletDb walletDb = await GetWalletDbAsync(walletID);

                // Remove card from table
                await DbCRUD<CardDb>.DeleteAsync(cardID,_context);

                CardProcessorInfo cardInfo = await ProcessorUtil.GetCardProcessorInfoAsync(walletDb.AccountID, _context);
                RemoveCardRequest removeCardRequest = new RemoveCardRequest()
                {
                    CardID = cardID,
                    CustomerID = FormatValue.NotNull(cardInfo) ? cardInfo.CustomerID : "",
                };

                await RemoveCardAsync(removeCardRequest);

                GetWalletContent walletContet = new GetWalletContent()
                {
                    GetBankAccounts = true,
                    GetChargeCards = true
                };

                // if it's default payment source - set to null
                MyWallet wallet = await WalletOperation.GetWalletAsync(_accountID, walletContet, _context);
                if (FormatValue.NotNull(wallet))
                {
                    WalletPaymentSource defaultPaymentSource = wallet.DefaultPaymentSource;
                    if (FormatValue.NotNull(defaultPaymentSource))
                    {
                        if (defaultPaymentSource.PaymentSourceID == cardID)
                        {
                            await WalletOperation.SetDefaultPaymentSourceAsync(_accountID, null, _context);
                        }
                    }
                }

                await WalletOperation.RefreshWalletCacheAsync(_accountID, _context, false);
            }
            catch (Exception ex)
            {
                LogError("WalletManager::RemoveCard", ex.Message);
            }
        }


        protected async Task RemoveBankAccountAsync(RemoveACHRequest requestRemoveACH)
        {
            try
            {
                InvokeResponse response = await InvokeAsync("scanpay_processor_remove_ach", JsonConvert.SerializeObject(requestRemoveACH),_context);
                if (FormatValue.NotNull(response))
                {
                    await WalletOperation.RefreshWalletCacheAsync(_accountID, _context, false);
                }
            }
            catch (Exception ex)
            {
                LogError("WalletManager::RemoveBankAccount", ex.Message);
            }
        }

        public async Task RemoveBankAccountAsync(string bankID)
        {
            try
            {  
                BankAccountDb bankDb = await GetBankDbAsync(bankID);
                if (FormatValue.NotNull(bankDb))
                {
                    // Remove bank from table 
                    await DbCRUD<BankAccountDb>.DeleteAsync(bankID, _context);
                }

                GetWalletContent walletContet = new GetWalletContent()
                {
                    GetBankAccounts = true,
                    GetChargeCards = true
                };

                // if it's default payment source - set to null
                MyWallet wallet = await WalletOperation.GetWalletAsync(_accountID, walletContet, _context);
                if (FormatValue.NotNull(wallet)) 
                {
                    WalletPaymentSource defaultPaymentSource = wallet.DefaultPaymentSource;
                    if (FormatValue.NotNull(defaultPaymentSource))
                    {
                        if (defaultPaymentSource.PaymentSourceID == bankID)
                        {
                            await WalletOperation.SetDefaultPaymentSourceAsync(_accountID, null, _context);
                        }
                    }
                }

                await WalletOperation.RefreshWalletCacheAsync(_accountID, _context, false);
            }
            catch (Exception ex)
            {
                LogError("WalletManager::RemoveBankAccountAsync", ex.Message);
            }
        }
#endif

        public async Task SetDefaultPaymentSourceAsync(SetDefaultPaymentSourceRequest request, ILambdaContext context)
        {
            try
            {
                if (FormatValue.NotNull(request))
                {
                    if (FormatValue.NotEmptyValue(request.AccountID))
                    {
                        if (FormatValue.NotNull(request.DefaultPaymentSource))
                        {
                            GetWalletRequest walletRequest = new GetWalletRequest()
                            {
                                AccountID = request.AccountID,
                                WalletContent = new GetWalletContent()
                                {
                                    GetBankAccounts = true,
                                    GetChargeCards = true
                                }
                            };

                            MyWallet myWallet = await WalletOperation.GetWalletAsync(walletRequest, context);
                            if (FormatValue.NotNull(myWallet))
                            {
                                await DbCRUD<WalletDb>.UpdateAsync(myWallet.WalletID, context, put: () => new WalletDb
                                {
                                    DefaultPaymentSource = request.DefaultPaymentSource
                                });

                                await WalletOperation.RefreshWalletCacheAsync(request.AccountID, context, false);
                            }
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not ResponseStatusException)
            {
                Logger.Error($"WalletManager::SetDefaultPaymentSourceAsync", ex, context);
                throw;
            }
        }

    }
}
