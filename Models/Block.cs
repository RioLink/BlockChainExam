using System;
using System.Collections.Generic;
using System.Text;

namespace BlockChainExam.Models
{
    public class Block
    {
        public int Index {  get; set; } //Порядковий номер блока
        public DateTime Timestamp { get; set; } //Час створення блоку
        public List<Transaction> Transactions { get; set; }
        public string Hash { get; set; } //Хеш поточного боока
        public string PreviousHash { get; set; } //Хеш наступного блока
        public long Nonce { get; set; }
        public double MiningDuration { get; set; }
        public string MerkleRoot { get; set; }
        public int Difficulty { get; set; }


        public Block(int index, List<Transaction> transactions, string previousHash)
        {
            Index = index;
            Transactions = transactions;
            Timestamp = DateTime.UtcNow;
            PreviousHash = previousHash;
            Hash = "";
            MerkleRoot = "";
            Nonce = 0;
        }
    }
}
