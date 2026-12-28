namespace MusicBeePlugin
{
  using System;
  using System.Collections.Generic;
  using System.Diagnostics;
  using System.IO;
  using System.IO.Pipes;
  using System.Runtime.Serialization;
  using System.Runtime.Serialization.Json;
#if NETFRAMEWORK
  using System.Security.AccessControl;
  using System.Security.Principal;
#endif
  using System.Threading;

  [DataContract]
  public class IpcMessage
  {
    [DataMember(Order = 1)]
    public int Id { get; set; }

    [DataMember(Order = 2)]
    public string Method { get; set; }

    [DataMember(Order = 3)]
    public string[] Args { get; set; }

    [DataMember(Order = 4)]
    public string Result { get; set; }

    [DataMember(Order = 5)]
    public string Error { get; set; }

    [DataMember(Order = 6)]
    public bool IsResponse { get; set; }
  }

  public sealed class PipeLink : IDisposable
  {
    public delegate string RequestHandler(string method, string[] args);

    readonly object _writeLock = new object();
    readonly object _waitLock = new object();
    readonly Dictionary<int, ManualResetEventSlim> _waiters = new Dictionary<int, ManualResetEventSlim>();
    readonly Dictionary<int, IpcMessage> _responses = new Dictionary<int, IpcMessage>();
    Stream _stream;
    Thread _reader;
    int _nextId;
    bool _disposed;
    int _closed;

    public RequestHandler OnRequest { get; set; }

    public event Action Closed;

    public static NamedPipeServerStream BeginServer(string pipeName)
    {
#if NETFRAMEWORK
      PipeSecurity security = new PipeSecurity();
      security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
      return new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
#else
      return new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
#endif
    }

    public static PipeLink Open(Stream stream)
    {
      PipeLink link = new PipeLink();
      link._stream = stream;
      return link;
    }

    public void StartReading()
    {
      if (_reader != null)
      {
        return;
      }

      _reader = new Thread(ReadLoop);
      _reader.IsBackground = true;
      _reader.Name = "DiscordBee Pipe";
      _reader.Start();
    }

    public static PipeLink Connect(string pipeName)
    {
#if NETFRAMEWORK
      NamedPipeClientStream client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
#else
      NamedPipeClientStream client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
#endif
      client.Connect(15000);
      return Open(client);
    }

    public string Call(string method, params string[] args)
    {
      int id = Interlocked.Increment(ref _nextId);
      ManualResetEventSlim waiter = new ManualResetEventSlim(false);
      lock (_waitLock)
      {
        _waiters[id] = waiter;
      }

      try
      {
        Write(new IpcMessage { Id = id, Method = method, Args = args, IsResponse = false });
        if (!waiter.Wait(20000))
        {
          throw new TimeoutException("Timed out waiting for " + method);
        }

        IpcMessage response;
        lock (_waitLock)
        {
          if (!_responses.TryGetValue(id, out response))
          {
            throw new IOException("The pipe closed while waiting for " + method);
          }
        }

        if (!string.IsNullOrEmpty(response.Error))
        {
          throw new InvalidOperationException(response.Error);
        }

        return response.Result ?? "";
      }
      finally
      {
        lock (_waitLock)
        {
          _waiters.Remove(id);
          _responses.Remove(id);
        }

        waiter.Dispose();
      }
    }

    public void Send(string method, params string[] args)
    {
      Write(new IpcMessage { Id = 0, Method = method, Args = args, IsResponse = false });
    }

    void ReadLoop()
    {
      try
      {
        while (!_disposed)
        {
          IpcMessage message = ReadMessage();
          if (message == null)
          {
            return;
          }

          if (message.IsResponse)
          {
            lock (_waitLock)
            {
              ManualResetEventSlim waiter;
              if (_waiters.TryGetValue(message.Id, out waiter))
              {
                _responses[message.Id] = message;
                try
                {
                  waiter.Set();
                }
                catch (ObjectDisposedException ex)
                {
                  Debug.WriteLine("DiscordBee pipe waiter already disposed: " + ex.Message);
                }
              }
            }

            continue;
          }

          int id = message.Id;
          string method = message.Method;
          string[] args = message.Args ?? new string[0];
          ThreadPool.QueueUserWorkItem(delegate
          {
            string result = "";
            string error = null;
            try
            {
              RequestHandler handler = OnRequest;
              if (handler != null)
              {
                result = handler(method, args) ?? "";
              }
            }
            catch (Exception ex)
            {
              error = ex.GetType().Name + ": " + ex.Message;
            }

            if (id != 0 && !_disposed)
            {
              try
              {
                Write(new IpcMessage { Id = id, IsResponse = true, Result = result, Error = error });
              }
              catch (Exception ex)
              {
                Debug.WriteLine("DiscordBee pipe response failed: " + ex);
              }
            }
          });
        }
      }
      catch (Exception ex)
      {
        Debug.WriteLine("DiscordBee pipe closed: " + ex);
      }
      finally
      {
        FailWaiters("The pipe closed.");
        RaiseClosed();
      }
    }

    void Write(IpcMessage message)
    {
      DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(IpcMessage));
      byte[] payload;
      using (MemoryStream buffer = new MemoryStream())
      {
        serializer.WriteObject(buffer, message);
        payload = buffer.ToArray();
      }

      byte[] length = BitConverter.GetBytes(payload.Length);
      lock (_writeLock)
      {
        if (_disposed || _stream == null)
        {
          throw new ObjectDisposedException("PipeLink");
        }

        _stream.Write(length, 0, 4);
        _stream.Write(payload, 0, payload.Length);
        _stream.Flush();
      }
    }

    IpcMessage ReadMessage()
    {
      byte[] lengthBytes = ReadExact(4);
      if (lengthBytes == null)
      {
        return null;
      }

      int length = BitConverter.ToInt32(lengthBytes, 0);
      if (length <= 0 || length > 32 * 1024 * 1024)
      {
        throw new InvalidDataException("Invalid pipe frame length " + length);
      }

      byte[] payload = ReadExact(length);
      if (payload == null)
      {
        return null;
      }

      DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(IpcMessage));
      using (MemoryStream buffer = new MemoryStream(payload))
      {
        return (IpcMessage)serializer.ReadObject(buffer);
      }
    }

    byte[] ReadExact(int count)
    {
      byte[] buffer = new byte[count];
      int got = 0;
      while (got < count)
      {
        int read = _stream.Read(buffer, got, count - got);
        if (read <= 0)
        {
          return null;
        }

        got += read;
      }

      return buffer;
    }

    void FailWaiters(string error)
    {
      lock (_waitLock)
      {
        foreach (KeyValuePair<int, ManualResetEventSlim> entry in _waiters)
        {
          if (!_responses.ContainsKey(entry.Key))
          {
            _responses[entry.Key] = new IpcMessage
            {
              Id = entry.Key,
              IsResponse = true,
              Error = error
            };
          }

          try
          {
            entry.Value.Set();
          }
          catch (ObjectDisposedException ex)
          {
            Debug.WriteLine("DiscordBee pipe waiter already disposed: " + ex.Message);
          }
        }
      }
    }

    void RaiseClosed()
    {
      if (Interlocked.Exchange(ref _closed, 1) == 0)
      {
        Action handler = Closed;
        if (handler != null)
        {
          handler();
        }
      }
    }

    public void Dispose()
    {
      _disposed = true;
      FailWaiters("The pipe closed.");
      if (_stream != null)
      {
        _stream.Dispose();
        _stream = null;
      }

      RaiseClosed();
    }
  }
}
