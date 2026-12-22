using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace MizanurTechPublisher
{
    public class GitHubException : Exception
    {
        public readonly int Status;
        public GitHubException(int status, string message) : base(message) { Status = status; }
    }

    // GitHub এর REST API। সব কাজ এখান দিয়ে, তাই আপনাকে GitHub সাইটে যেতে হয় না।
    public class GitHub
    {
        private readonly string _token, _owner, _repo, _branch, _api, _uploads;

        public GitHub(string token, string owner, string repo, string branch,
            string api = "https://api.github.com", string uploads = "https://uploads.github.com")
        {
            _token = token; _owner = owner; _repo = repo; _branch = branch; _api = api; _uploads = uploads;
        }

        private string Repo { get { return "/repos/" + _owner + "/" + _repo; } }

        private HttpWebRequest Request(string method, string url)
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = method;
            request.UserAgent = "MizanurTechPublisher";
            request.Accept = "application/vnd.github+json";
            request.Headers["Authorization"] = "Bearer " + _token;
            return request;
        }

        private static Dictionary<string, object> Send(HttpWebRequest request)
        {
            try
            {
                using (var response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    string text = reader.ReadToEnd();
                    if (text.Length == 0) return new Dictionary<string, object>();
                    return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(text);
                }
            }
            catch (WebException ex)
            {
                var response = ex.Response as HttpWebResponse;
                if (response == null) throw new GitHubException(0, "ইন্টারনেট সংযোগ সমস্যা: " + ex.Message);
                int status = (int)response.StatusCode;
                string hint = status == 401 ? "টোকেন ভুল অথবা মেয়াদ শেষ।"
                    : status == 403 ? "টোকেনের অনুমতি নেই (Contents: Read and write দিন)।"
                    : status == 404 ? "পাওয়া যায়নি (repo এর নাম ও টোকেন দেখুন)।"
                    : status == 409 || status == 422 ? "GitHub অনুরোধটি নেয়নি। রিফ্রেশ করে আবার করুন।"
                    : ex.Message;
                response.Close();
                throw new GitHubException(status, "GitHub (" + status + "): " + hint);
            }
        }

        private Dictionary<string, object> Json(string method, string path, object body = null)
        {
            var request = Request(method, _api + path);
            if (body != null)
            {
                byte[] data = Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(body));
                request.ContentType = "application/json";
                request.ContentLength = data.Length;
                using (var stream = request.GetRequestStream()) stream.Write(data, 0, data.Length);
            }
            return Send(request);
        }

        private Dictionary<string, object> TryGet(string path)
        {
            try { return Json("GET", path); }
            catch (GitHubException ex) { if (ex.Status == 404) return null; throw; }
        }

        public void Check()
        {
            var info = Json("GET", Repo);
            object permissions;
            if (info.TryGetValue("private", out permissions) && true.Equals(permissions))
                throw new GitHubException(0, "repo টি private। কাস্টমার ডাউনলোড করতে পারবে না, public করুন।");
        }

        // null = ফাইলটি এখনো নেই
        public string ReadFile(string path, out string sha)
        {
            sha = null;
            var file = TryGet(Repo + "/contents/" + path + "?ref=" + Uri.EscapeDataString(_branch));
            if (file == null) return null;
            sha = (string)file["sha"];
            return Encoding.UTF8.GetString(Convert.FromBase64String((string)file["content"])).TrimStart('\uFEFF');
        }

        public string WriteFile(string path, byte[] content, string sha, string message)
        {
            var body = new Dictionary<string, object>
            {
                { "message", message }, { "content", Convert.ToBase64String(content) }, { "branch", _branch }
            };
            if (sha != null) body["sha"] = sha;
            var result = Json("PUT", Repo + "/contents/" + path, body);
            return (string)((Dictionary<string, object>)result["content"])["sha"];
        }

        public string RawUrl(string path)
        {
            return "https://raw.githubusercontent.com/" + _owner + "/" + _repo + "/" + _branch + "/" + path;
        }

        private long ReleaseId(string tag)
        {
            var release = TryGet(Repo + "/releases/tags/" + Uri.EscapeDataString(tag))
                ?? Json("POST", Repo + "/releases", new Dictionary<string, object>
                    { { "tag_name", tag }, { "name", tag }, { "target_commitish", _branch } });
            return Convert.ToInt64(release["id"]);
        }

        // Release বানিয়ে ফাইল আপলোড করে ডাউনলোড লিংক ফেরত দেয়
        public string Upload(string tag, string assetName, string file, Action<int> progress)
        {
            long release = ReleaseId(tag);
            DeleteAsset(release, assetName);

            var request = Request("POST", _uploads + Repo + "/releases/" + release + "/assets?name=" + Uri.EscapeDataString(assetName));
            request.ContentType = "application/octet-stream";
            request.AllowWriteStreamBuffering = false;      // বড় ফাইল মেমোরিতে জমা হয় না
            request.Timeout = System.Threading.Timeout.Infinite;
            using (var input = File.OpenRead(file))
            {
                request.ContentLength = input.Length;
                using (var output = request.GetRequestStream())
                {
                    var buffer = new byte[81920];
                    long sent = 0;
                    int read, last = -1;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        output.Write(buffer, 0, read);
                        sent += read;
                        int percent = (int)(sent * 100 / input.Length);
                        if (percent != last && progress != null) progress(last = percent);
                    }
                }
            }
            return (string)Send(request)["browser_download_url"];
        }

        // একই নামের ফাইল আগে থেকে থাকলে (আগের চেষ্টা) সরানো হয়
        private void DeleteAsset(long release, string assetName)
        {
            for (int page = 1; page <= 3; page++)
            {
                var request = Request("GET", _api + Repo + "/releases/" + release + "/assets?per_page=100&page=" + page);
                object[] assets;
                using (var response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    assets = (object[])new JavaScriptSerializer().DeserializeObject(reader.ReadToEnd());
                foreach (var asset in assets.Cast<Dictionary<string, object>>().Where(a => (string)a["name"] == assetName))
                    Json("DELETE", Repo + "/releases/assets/" + Convert.ToInt64(asset["id"]));
                if (assets.Length < 100) return;
            }
        }
    }
}
