using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace LanDrop;

/// <summary>
/// Responde ao celular que perdeu o endereco deste PC. O celular pergunta para a rede toda com um numero sorteado;
/// a resposta traz o endereco e uma prova (HMAC) de que quem responde conhece a chave do QR code. A chave nunca viaja aqui.
/// </summary>
public sealed class Beacon(Pairing pairing, int port, bool onlyHere)
{
    public const string Ask = "LANDROP?", Reply = "LANDROP!", Search = "LANDROP*";
    public const int NonceSize = 16;

    public void Start()
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try { socket.Bind(new IPEndPoint(onlyHere ? IPAddress.Loopback : IPAddress.Any, port)); }
        catch (SocketException) { socket.Dispose(); return; } // sem isto, resta ler o QR code de novo
        _ = Task.Run(() => Listen(socket));
    }

    async Task Listen(Socket socket)
    {
        var buffer = new byte[64];
        while (true)
        {
            try
            {
                var got = await socket.ReceiveFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0));
                var from = (IPEndPoint)got.RemoteEndPoint;
                // A busca do app: so repete a pergunta, e o celular vem perguntar em /quem.
                if (got.ReceivedBytes == Search.Length + NonceSize && buffer.AsSpan(0, Search.Length).SequenceEqual(Encoding.ASCII.GetBytes(Search)))
                {
                    await socket.SendToAsync(buffer.AsMemory(0, got.ReceivedBytes), SocketFlags.None, from);
                    continue;
                }
                // O app ate a 0.2.1 procurava assim.
                if (got.ReceivedBytes != Ask.Length + NonceSize || !buffer.AsSpan(0, Ask.Length).SequenceEqual(Encoding.ASCII.GetBytes(Ask))) continue;
                if (Answer(pairing.Key, buffer.AsSpan(Ask.Length, NonceSize), Facing(from), port) is { } answer) await socket.SendToAsync(answer, SocketFlags.None, from);
            }
            catch (SocketException) { } // o celular saiu da rede no meio
        }
    }

    /// <summary>"LANDROP!", endereco (4), porta (2) e a prova (32).</summary>
    public static byte[] Answer(string key, ReadOnlySpan<byte> nonce, IPAddress address, int port)
    {
        var place = new byte[6];
        address.GetAddressBytes().CopyTo(place, 0);
        BinaryPrimitives.WriteUInt16BigEndian(place.AsSpan(4), (ushort)port);
        // O endereco entra na prova: quem repassar a resposta de outro nao consegue por o proprio no lugar.
        byte[] proven = [.. Encoding.ASCII.GetBytes("landrop-achar"), .. nonce, .. place];
        return [.. Encoding.ASCII.GetBytes(Reply), .. place, .. HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), proven)];
    }

    /// <summary>O endereco deste PC na rede de quem perguntou.</summary>
    static IPAddress Facing(IPEndPoint other)
    {
        using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        probe.Connect(other); // em UDP isto so escolhe a placa, nada e enviado
        return ((IPEndPoint)probe.LocalEndPoint!).Address;
    }
}
