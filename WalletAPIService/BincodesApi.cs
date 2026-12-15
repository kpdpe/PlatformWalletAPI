using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using static ScanPay.Utility.Model.ResponseStatusException;

namespace ScanPay.Wallet.WalletServices
{
    public class BincodesApi
    {
        protected static HttpClient _client = new HttpClient();
        protected string _url = "";

        protected BincodesApi()
        {
        }

        public BincodesApi(string url)
        {
            _url = url;
        }

        protected async Task CheckForErrorAsync(HttpResponseMessage response)
        {
            if (response.StatusCode == System.Net.HttpStatusCode.OK)
            {
                return;
            }

            throw ResponseStatusFactory.BadRequest(await response.Content.ReadAsStringAsync());
        }

        public string Url
        {
            get { return _url; }
        }

        public async Task<string> InvokeGetAsync()
        {
            HttpResponseMessage response = await _client.GetAsync(_url);
            await CheckForErrorAsync(response);

            string result = await response.Content.ReadAsStringAsync();
            result = result.TrimStart('\"');
            result = result.TrimEnd('\"');
            result = result.Replace("\\", "");

            return result;
        }
    }
}
