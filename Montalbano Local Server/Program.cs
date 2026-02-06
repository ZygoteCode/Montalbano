using OsintSnowSharp;
using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OsintSnowSharp.SearchTypes;
using OsintCatSharp;

public class Program
{
    public static void Main()
    {
        Log("Starting local server, please wait a while.");

        OsintSnowCore osintSnowCore = new OsintSnowCore(File.ReadAllText("OSINTSNOW_API_KEY.txt"));
        OsintCatCore osintCatCore = new OsintCatCore(File.ReadAllText("OSINTCAT_API_KEY.txt"));

        Console.WriteLine(osintCatCore.UsernameLookup("BlackOutFullHD"));

        Montalbano montalbano = new Montalbano();

        Console.Title = "Montalbano | Local Server";

        HttpListener listener = new HttpListener();
        listener.Prefixes.Add("http://localhost:5000/ws/");
        listener.Start();

        string executablePath = System.Environment.ProcessPath!;
        string currentDirectory = Path.GetDirectoryName(executablePath)!;
        string cacheDirectory = Path.Join(currentDirectory, "cache");

        if (!Directory.Exists(cacheDirectory))
        {
            Directory.CreateDirectory(cacheDirectory);
        }

        ConcurrentDictionary<Guid, WebSocket> clients = new ConcurrentDictionary<Guid, WebSocket>();

        _ = Task.Run(async () =>
        {
            Log("Succesfully started local server!");

            while (true)
            {
                HttpListenerContext context = await listener.GetContextAsync();

                if (context.Request.IsWebSocketRequest)
                {
                    HttpListenerWebSocketContext wsContext = await context.AcceptWebSocketAsync(null);
                    WebSocket socket = wsContext.WebSocket;
                    Guid id = Guid.NewGuid();
                    clients.TryAdd(id, socket);
                    Log($"A new client has been connected :: {id}");

                    _ = Task.Run(async () =>
                    {
                        byte[] buffer = new byte[4096];

                        try
                        {
                            while (socket.State == WebSocketState.Open)
                            {
                                WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, CancellationToken.None);
                                
                                if (result.MessageType == WebSocketMessageType.Close)
                                {
                                    break;
                                }

                                string receivedMessage = Encoding.UTF8.GetString(buffer, 0, result.Count);
                                string messageToSend = "";
                                string hashedString = CreateMD5(receivedMessage);
                                string hashedFile = Path.Join(cacheDirectory, hashedString + ".json");
                                Log($"Received a new request. Checking if in cache :: {hashedString}");

                                if (File.Exists(hashedFile))
                                {
                                    Log("Already in cache! Sending response.");
                                    messageToSend = File.ReadAllText(hashedFile);
                                    byte[] reply1 = Encoding.UTF8.GetBytes(messageToSend);
                                    await socket.SendAsync(reply1, WebSocketMessageType.Text, true, CancellationToken.None);
                                    continue;
                                }

                                Log("Not in cache, sending request to networking processor.");

                                if (receivedMessage.StartsWith("USERNAME"))
                                {
                                    receivedMessage = receivedMessage.Substring("USERNAME".Length, receivedMessage.Length - "USERNAME".Length);
                                    Log($"Processing a Username OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["osintsnow"] = msg => osintSnowCore.GetOsintSnow().Search(msg, OsintSnowSearchType.Username),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["inf0sec"] = msg => osintSnowCore.GetInf0Sec().Username(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["room101"] = msg => osintSnowCore.GetRoom101().Search(msg),
                                        ["crowsint"] = msg => osintSnowCore.GetCrowsint().Search(msg, CrowsintSearchType.Username),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        // ["osintcat_username"] = msg => osintCatCore.Username(msg),
                                        // ["osintcat_github"] = msg => osintCatCore.GitHubUsername(msg),
                                        // ["osintcat_minecraft"] = msg => osintCatCore.Minecraft(msg),
                                        // ["osintsnow_xbox_lookup"] = msg => osintSnowCore.GetXBOX().Search(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Username OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("EMAIL"))
                                {
                                    receivedMessage = receivedMessage.Substring("EMAIL".Length, receivedMessage.Length - "EMAIL".Length);
                                    Log($"Processing a Email OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["osintsnow"] = msg => osintSnowCore.GetOsintSnow().Search(msg, OsintSnowSearchType.Email),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["inf0sec"] = msg => osintSnowCore.GetInf0Sec().HLR(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["seon1"] = msg => osintSnowCore.GetSEON().Search(msg),
                                        ["seon2"] = msg => osintSnowCore.GetSEON().Search(msg, SeonSearchType.Email),
                                        ["crowsint"] = msg => osintSnowCore.GetCrowsint().Search(msg, CrowsintSearchType.Email),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        //["osintcat_breach"] = msg => osintCatCore.BreachLookup(msg),
                                        //["osintcat_github"] = msg => osintCatCore.GitHubOSINT(msg),
                                        // ["intelx"] = msg => osintSnowCore.GetIntelX().SearchInIdentityPortal(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Email OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("IPADDRESS"))
                                {
                                    receivedMessage = receivedMessage.Substring("IPADDRESS".Length, receivedMessage.Length - "IPADDRESS".Length);
                                    Log($"Processing a IP Address OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["osintsnow"] = msg => osintSnowCore.GetOsintSnow().Search(msg, OsintSnowSearchType.IP),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["seon1"] = msg => osintSnowCore.GetSEON().Search(msg),
                                        ["seon2"] = msg => osintSnowCore.GetSEON().Search(msg, SeonSearchType.IP),
                                        ["crowsint"] = msg => osintSnowCore.GetCrowsint().Search(msg, CrowsintSearchType.IP),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        ["osintcat_breach"] = msg => osintCatCore.BreachLookup(msg),
                                        ["osintcat_ip"] = msg => osintCatCore.IpInfo(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed IP Address OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("DOMAIN"))
                                {
                                    receivedMessage = receivedMessage.Substring("DOMAIN".Length, receivedMessage.Length - "DOMAIN".Length);
                                    Log($"Processing a Domain OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["osintsnow"] = msg => osintSnowCore.GetOsintSnow().Search(msg, OsintSnowSearchType.Domain),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        ["osintcat_domain"] = msg => osintCatCore.Domain(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Domain OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("PHONE"))
                                {
                                    receivedMessage = receivedMessage.Substring("PHONE".Length, receivedMessage.Length - "PHONE".Length);
                                    Log($"Processing a Phone OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["osintsnow"] = msg => osintSnowCore.GetOsintSnow().Search(msg, OsintSnowSearchType.Phone),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["inf0sec"] = msg => osintSnowCore.GetInf0Sec().HLR(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["seon1"] = msg => osintSnowCore.GetSEON().Search(msg),
                                        ["seon2"] = msg => osintSnowCore.GetSEON().Search(msg, SeonSearchType.Phone),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        ["osintcat_breach"] = msg => osintCatCore.BreachLookup(msg),
                                        ["osintcat_phone"] = msg => osintCatCore.PhoneOSINT(msg),
                                        // ["montalbano_whatsapposint"] = msg => montalbano.WhatsAppOSINT(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Phone OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("HASH"))
                                {
                                    receivedMessage = receivedMessage.Substring("HASH".Length, receivedMessage.Length - "HASH".Length);
                                    Log($"Processing a Hash OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["osintsnow"] = msg => osintSnowCore.GetOsintSnow().Search(msg, OsintSnowSearchType.Hash),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        ["osintcat"] = msg => osintCatCore.BreachLookup(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Hash OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("PASSWORD"))
                                {
                                    receivedMessage = receivedMessage.Substring("PASSWORD".Length, receivedMessage.Length - "PASSWORD".Length);
                                    Log($"Processing a Password OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["crowsint"] = msg => osintSnowCore.GetCrowsint().Search(msg, CrowsintSearchType.Password),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        ["osintcat"] = msg => osintCatCore.BreachLookup(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Password OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("DISCORD"))
                                {
                                    receivedMessage = receivedMessage.Substring("DISCORD".Length, receivedMessage.Length - "DISCORD".Length);
                                    Log($"Processing a Discord OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["osintsnow"] = msg => osintSnowCore.GetOsintSnow().Search(msg, OsintSnowSearchType.Discord),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec"] = msg => osintSnowCore.GetInf0Sec().Discord(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["genesisosint"] = msg => osintSnowCore.GetGenesisOSINT().Search(msg, GenesisOsintSearchType.Discord),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        ["osintcat_discord"] = msg => osintCatCore.DiscordLookup(msg),
                                        ["osintcat_discord_monitor"] = msg => osintCatCore.DiscordMonitor(msg),
                                        ["osintcat_discord_to_roblox"] = msg => osintCatCore.DiscordToRoblox(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Discord OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("STEAM"))
                                {
                                    receivedMessage = receivedMessage.Substring("STEAM".Length, receivedMessage.Length - "STEAM".Length);
                                    Log($"Processing a Steam OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["osintsnow"] = msg => osintSnowCore.GetOsintSnow().Search(msg, OsintSnowSearchType.SteamID),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        ["genesisosint"] = msg => osintSnowCore.GetGenesisOSINT().Search(msg, GenesisOsintSearchType.SteamID),
                                        ["osintcat"] = msg => osintCatCore.BreachLookup(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Steam OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("CRYPTO"))
                                {
                                    receivedMessage = receivedMessage.Substring("CRYPTO".Length, receivedMessage.Length - "CRYPTO".Length);
                                    Log($"Processing a Crypto Address OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["kraken"] = msg => osintSnowCore.GetKraken().Search(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Crypto Address OSINT request :: {receivedMessage} :: {hashedString}");
                                }
                                else if (receivedMessage.StartsWith("NAME"))
                                {
                                    receivedMessage = receivedMessage.Substring("NAME".Length, receivedMessage.Length - "NAME".Length);
                                    Log($"Processing a Name OSINT request :: {receivedMessage}");

                                    var sources = new Dictionary<string, Func<string, string>>
                                    {
                                        ["akula"] = msg => osintSnowCore.GetAkula().Search(msg),
                                        ["breachbase"] = msg => osintSnowCore.GetBreachBase().Search(msg),
                                        ["breachvip"] = msg => osintSnowCore.GetBreachVIP().Search(msg),
                                        ["osintsnow"] = msg => osintSnowCore.GetOsintSnow().Search(msg, OsintSnowSearchType.Username),
                                        ["hackcheck"] = msg => osintSnowCore.GetHackCheck().Search(msg),
                                        ["inf0sec_leaks"] = msg => osintSnowCore.GetInf0Sec().Leaks(msg),
                                        ["intelvault"] = msg => osintSnowCore.GetIntelVault().Search(msg),
                                        ["xkeyscore"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScore),
                                        ["xkeyscore_old"] = msg => osintSnowCore.GetKeyScore().Search(msg, KeyScoreSearchType.XKeyScoreOld),
                                        ["leakcheck"] = msg => osintSnowCore.GetLeakCheck().Search(msg),
                                        ["leakosint"] = msg => osintSnowCore.GetLeakOSINT().Search(msg),
                                        ["leaksight"] = msg => osintSnowCore.GetLeakSight().Search(msg),
                                        ["oathnet_breaches"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.Breaches),
                                        ["oathnet_stealerlogs"] = msg => osintSnowCore.GetOathNet().Search(msg, OathNetSearchType.StealerLogs),
                                        // ["osintcat"] = msg => osintCatCore.BreachLookup(msg)
                                    };

                                    ConcurrentDictionary<string, JsonNode> dictionary = new();

                                    Parallel.ForEach(sources, kv =>
                                    {
                                        var result = kv.Value(receivedMessage);
                                        dictionary[kv.Key] = JsonNode.Parse(result)!;
                                    });

                                    JsonObject jsonObject = new JsonObject();

                                    foreach (KeyValuePair<string, JsonNode> kv in dictionary)
                                    {
                                        jsonObject[kv.Key] = kv.Value;
                                    }

                                    string dictionaryJson = jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                                    messageToSend = dictionaryJson;
                                    File.WriteAllText(hashedFile, dictionaryJson);
                                    Log($"Succesfully processed Name OSINT request :: {receivedMessage} :: {hashedString}");
                                }

                                byte[] reply = Encoding.UTF8.GetBytes(messageToSend);
                                await socket.SendAsync(reply, WebSocketMessageType.Text, true, CancellationToken.None);
                            }
                        }
                        catch
                        {
                        
                        }
                    });
                }
                else
                {
                    context.Response.StatusCode = 400;
                    context.Response.Close();
                }
            }
        });

        while (true)
        {
            Console.ReadLine();
        }
    }

    public static string CreateMD5(string input)
    {
        using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
        {
            byte[] inputBytes = System.Text.Encoding.ASCII.GetBytes(input);
            byte[] hashBytes = md5.ComputeHash(inputBytes);
            return Convert.ToHexString(hashBytes).ToLower();
        }
    }

    public static void Log(string logLine)
    {
        Console.WriteLine($"[{DateTime.Now.ToShortDateString()} {DateTime.Now.ToLongTimeString()}] Montalbano -> {logLine}");
    }
}
