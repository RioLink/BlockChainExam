using BlockChainExam.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace BlockChainExam.Services
{
    internal class BlockChainDisplayService
    {
        public void PrintBlockChain(List<Block> chain)
        {
            foreach (var block in chain)
            {
                Console.WriteLine($"Index: {block.Index}");
                Console.WriteLine($"Timestamp: {block.Timestamp}");

                Console.WriteLine($"Hash: {block.Hash}");
                Console.WriteLine($"Nonce: {block.Nonce}");
                Console.WriteLine($"Difficulty: {block.Difficulty}");
                Console.WriteLine($"Previous Hash: {block.PreviousHash}");

                PrintTransactions(block.Transactions);

                Console.WriteLine(new string('-', 50));
            }
        }

        public void PrintChainValidity(bool isValid) 
        {
            if (isValid)
            {
                Console.WriteLine("The blockchain is valid.");
            }
            else 
            {

                Console.WriteLine("The blockchain is not valid.");
            }
        }

        public void PrintTransactions(List<Transaction> transactions) 
        {
            foreach (var transaction in transactions) 
            {
                Console.WriteLine($"From: {transaction.From}");
                Console.WriteLine($"To: {transaction.To}");
                Console.WriteLine($"Amount: {transaction.Amount} {transaction.TokenSymbol}");
                Console.WriteLine($"Fee: {transaction.Fee} MAIN");
                Console.WriteLine(new string('-', 30));
            }
        }
    }
}
