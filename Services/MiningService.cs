using BlockChainExam.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace BlockChainExam.Services
{
    internal class MiningService
    {
        private readonly HashingService _hashingService;

        public MiningService()
        {
            _hashingService = new HashingService();
        }

        public void MineBlock(Block block, int difficulty)
        {
            var target = new string('0', difficulty);

            while(true) 
            {
                if(block.Nonce % 10000 == 0) 
                {
                    Console.Write(".");
                }

                block.Hash = _hashingService.ComputeHash(block);

                if(block.Hash.StartsWith(target)) 
                {
                    break;
                }

                block.Nonce++;
            }
        }
    }
}
