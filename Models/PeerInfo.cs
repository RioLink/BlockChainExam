namespace BlockChainExam.Models
{
    public class PeerInfo
    {
        public string Host { get; set; }
        public int Port { get; set; }

        public PeerInfo(string host, int port)
        {
            Host = host;
            Port = port;
        }
    }
}
