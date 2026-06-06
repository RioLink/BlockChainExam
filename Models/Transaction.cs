using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockChainExam.Models
{
    public class Transaction
    {
        public string Id { get; set; }

        public string From { get; set; }

        public string To { get; set; }

        public decimal Amount { get; set; }

        public decimal Fee { get; set; }

        public string TokenSymbol { get; set; } = "MAIN";

        public DateTime TimeStamp { get; set; }

        public byte[]? SenderPublicKey { get; set; }

        public byte[]? Signature { get; set; }

        public Transaction(
            string from,
            string to,
            decimal amount,
            decimal fee = 0,
            string tokenSymbol = "MAIN")
        {
            From = from;
            To = to;
            Amount = amount;
            Fee = fee;
            TokenSymbol = (tokenSymbol ?? "MAIN").Trim().ToUpperInvariant();
            TimeStamp = DateTime.Now;
            Id = Guid.NewGuid().ToString();
        }

        public byte[] GetDataToSign()
        {
            var data = $"{From}{To}{Amount}{Fee}{TokenSymbol}{TimeStamp:o}";
            return Encoding.UTF8.GetBytes(data);
        }

        public string ToRowString()
        {
            string signatureHex = Signature != null
                ? Convert.ToHexString(Signature)
                : "";

            return $"{Id}\t{From}\t{To}\t{Amount}\t{Fee}\t{TokenSymbol}\t{TimeStamp:o}\t{signatureHex}";
        }

        public override string ToString()
        {
            return $"Transaction ID: {Id}, From: {From}, To: {To}, Amount: {Amount} {TokenSymbol}, Fee: {Fee} MAIN, TimeStamp: {TimeStamp:o}";
        }
    }
}
