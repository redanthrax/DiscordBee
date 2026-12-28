namespace MusicBeePlugin
{
  using System;
  using System.Collections.Generic;
  using System.IO;
  using System.Runtime.Serialization;
  using System.Runtime.Serialization.Json;
  using System.Text;

  [DataContract]
  public class MetadataPair
  {
    [DataMember(Order = 1)]
    public string Key { get; set; }

    [DataMember(Order = 2)]
    public string Value { get; set; }
  }

  public static class MetadataSnapshot
  {
    public static string Encode(Dictionary<string, string> values)
    {
      MetadataPair[] pairs = new MetadataPair[values.Count];
      int index = 0;
      foreach (KeyValuePair<string, string> entry in values)
      {
        pairs[index++] = new MetadataPair
        {
          Key = entry.Key,
          Value = entry.Value ?? ""
        };
      }

      DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(MetadataPair[]));
      using (MemoryStream buffer = new MemoryStream())
      {
        serializer.WriteObject(buffer, pairs);
        return Encoding.UTF8.GetString(buffer.ToArray());
      }
    }

    public static Dictionary<string, string> Decode(string payload)
    {
      Dictionary<string, string> values = new Dictionary<string, string>();
      if (string.IsNullOrEmpty(payload))
      {
        return values;
      }

      DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(MetadataPair[]));
      using (MemoryStream buffer = new MemoryStream(Encoding.UTF8.GetBytes(payload)))
      {
        MetadataPair[] pairs = serializer.ReadObject(buffer) as MetadataPair[];
        if (pairs == null)
        {
          return values;
        }

        foreach (MetadataPair pair in pairs)
        {
          if (pair != null && !string.IsNullOrEmpty(pair.Key) && !values.ContainsKey(pair.Key))
          {
            values.Add(pair.Key, pair.Value ?? "");
          }
        }
      }

      return values;
    }
  }
}
