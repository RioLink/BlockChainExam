using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace BlockChainExam.Models
{
    public class Wallet
    {
        public string Name { get; }

        public string Address { get; }

        public byte[] PublicKey { get; }

        private byte[] PrivateKey { get; }

        public Wallet(string name, string address, byte[] publicKey, byte[] privateKey)
        {
            Name = name;
            Address = address;
            PublicKey = publicKey;
            PrivateKey = privateKey;
        }

        public byte[] Sign(byte[] data)
        {
            using var ecdsa = System.Security.Cryptography.ECDsa.Create();

            ecdsa.ImportECPrivateKey(PrivateKey, out _);

            return ecdsa.SignData(data, System.Security.Cryptography.HashAlgorithmName.SHA256);
        }

        internal byte[] ExportPrivateKey()
        {
            return PrivateKey.ToArray();
        }
    }
}
