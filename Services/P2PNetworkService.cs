using BlockChainExam.Models;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace BlockChainExam.Services
{
    public class P2PNetworkService
    {
        private readonly int _port;
        private readonly List<PeerInfo> _peers;
        private readonly BlockChainService _blockChainService;

        public P2PNetworkService(int port, BlockChainService blockChainService, List<PeerInfo>? peers = null)
        {
            _port = port;
            _blockChainService = blockChainService;
            _peers = peers ?? new List<PeerInfo>();
        }

        public void Start()
        {
            Task.Run(StartServerAsync);
            Console.WriteLine($"P2P Network Service started on port {_port}");
        }

        private async Task StartServerAsync()
        {
            var listener = new TcpListener(IPAddress.Any, _port);
            listener.Start();
            Debug.WriteLine($"P2P Network Service started on port {_port}");

            while (true)
            {
                var client = await listener.AcceptTcpClientAsync();
                Debug.WriteLine("New peer connected");
                _ = Task.Run(() => HandlePeerAsync(client));
            }
        }

        private async Task HandlePeerAsync(TcpClient client)
        {
            try
            {
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream);

                var json = await reader.ReadLineAsync();

                if (json == null)
                {
                    return;
                }

                var message = JsonSerializer.Deserialize<P2PMessage>(json);

                if (message != null)
                {
                    await CommandExecutor(message);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to handle peer message: {ex.Message}");
            }
        }

        private Task CommandExecutor(P2PMessage message)
        {
            if (message.Type == "NEW_BLOCK")
            {
                var block = JsonSerializer.Deserialize<Block>(message.Data);

                if (block != null)
                {
                    if (_blockChainService.TryAddBlockFromPeer(block))
                    {
                        Debug.WriteLine("New Block added from peer");
                        Console.WriteLine($"New Block added from peer: Index {block.Index}, Hash {block.Hash}");
                    }
                    else
                    {
                        Debug.WriteLine("Peer block rejected");
                        Console.WriteLine($"Peer block rejected: Index {block.Index}, Hash {block.Hash}");
                    }
                }
            }

            if (message.Type == "REQUEST_CHAIN")
            {
                var responseMessage = new P2PMessage("CHAIN_RESPONSE", JsonSerializer.Serialize(_blockChainService.Chain));
                _ = BroadcastMessageAsync(responseMessage);
            }

            if (message.Type == "CHAIN_RESPONSE")
            {
                var chain = JsonSerializer.Deserialize<List<Block>>(message.Data);

                if (chain != null)
                {
                    if (_blockChainService.ResolveConflicts(chain))
                    {
                        Debug.WriteLine("Chain replaced from peer");
                        Console.WriteLine("Chain replaced from peer");
                    }
                    else
                    {
                        Debug.WriteLine("Peer chain rejected");
                    }
                }
            }

            return Task.CompletedTask;
        }

        public async Task BroadcastBlockAsync(Block block)
        {
            var message = new P2PMessage("NEW_BLOCK", JsonSerializer.Serialize(block));
            await BroadcastMessageAsync(message);
        }

        public async Task BroadcastMessageAsync(P2PMessage p2PMessage)
        {
            var json = JsonSerializer.Serialize(p2PMessage);

            foreach (var peer in _peers)
            {
                await SendMessageAsync(peer, json);
            }
        }

        private async Task SendMessageAsync(PeerInfo peer, string message)
        {
            try
            {
                using var client = new TcpClient(peer.Host, peer.Port);
                using var stream = client.GetStream();
                using var writer = new StreamWriter(stream) { AutoFlush = true };
                await writer.WriteLineAsync(message);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to send message to {peer.Host}:{peer.Port} - {ex.Message}");
            }
        }
    }
}
