using BlockChainExam.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace BlockChainExam.Services
{
    public class BlockChainService
    {
        public List<Block> Chain { get; set; }

        public List<Transaction> PendingTransactions { get; set; }

        public decimal MiningReward { get; set; } = 50;

        public int MaxTransactionsPerBlock { get; set; } = 5;

        public int Difficulty { get; set; } = 3;

        private readonly int _targetBlockTime = 2;
        private readonly int _adjustmentInterval = 5;
        private readonly decimal _initialReward = 50;
        private readonly int _halvingInterval = 3;

        private readonly HashingService _hashingService;
        private readonly MiningService _miningService;
        private readonly TransactionService _transactionService;
        private readonly FileService _fileService;

        public BlockChainService(FileService fileService)
        {
            Chain = new List<Block>();
            PendingTransactions = new List<Transaction>();
            _fileService = fileService;

            _hashingService = new HashingService();
            CreateGenesisBlock();

            _miningService = new MiningService();
            _transactionService = new TransactionService(new WalletService());

            var loadedChain = _fileService.LoadChain();
            if (loadedChain.Any())
            {
                Chain = loadedChain;
            }
        }

        private void CreateGenesisBlock()
        {
            var genesisBlock = new Block(0, new List<Transaction>(), "0");
            genesisBlock.Timestamp = new DateTime(2024, 1, 1);

            genesisBlock.Hash = _hashingService.ComputeHash(genesisBlock);

            Chain.Add(genesisBlock);
        }

        public void AddTransaction(Transaction transaction)
        {
            var validation = _transactionService.ValidateTransaction(transaction);
            if (!validation.isValid)
            {
                throw new Exception(validation.errorMessage);
            }

            if (transaction.From == "MINT")
            {
                var tokenAlreadyExists = Chain
                    .SelectMany(block => block.Transactions)
                    .Concat(PendingTransactions)
                    .Any(existingTransaction =>
                        existingTransaction.From == "MINT" &&
                        string.Equals(
                            existingTransaction.TokenSymbol,
                            transaction.TokenSymbol,
                            StringComparison.OrdinalIgnoreCase));

                if (tokenAlreadyExists)
                {
                    throw new Exception(
                        $"Token '{transaction.TokenSymbol}' has already been minted.");
                }

                if (GetPendingBalance(transaction.To, "MAIN") < transaction.Fee)
                {
                    throw new Exception(
                        $"Insufficient MAIN balance to pay the minting fee.");
                }
            }
            else if (transaction.From != "COINBASE")
            {
                var tokenSymbol = transaction.TokenSymbol;

                if (string.Equals(tokenSymbol, "MAIN", StringComparison.OrdinalIgnoreCase))
                {
                    if (GetPendingBalance(transaction.From, "MAIN") <
                        transaction.Amount + transaction.Fee)
                    {
                        throw new Exception(
                            $"Insufficient MAIN balance for transaction and fee.");
                    }
                }
                else
                {
                    if (GetPendingBalance(transaction.From, tokenSymbol) <
                        transaction.Amount)
                    {
                        throw new Exception(
                            $"Insufficient {tokenSymbol} balance for transaction.");
                    }

                    if (GetPendingBalance(transaction.From, "MAIN") <
                        transaction.Fee)
                    {
                        throw new Exception(
                            "Insufficient MAIN balance to pay the transaction fee.");
                    }
                }
            }

            PendingTransactions.Add(transaction);
        }

        public Block MinePendingTransactions(string minerAddress)
        {
            return MinePendingTransactions(minerAddress, PendingTransactions.Count);
        }

        public Block MinePendingTransactions(Wallet minerWallet, int max)
        {
            return MinePendingTransactions(minerWallet.Address, max);
        }

        private Block MinePendingTransactions(string minerAddress, int max)
        {
            var transactionsToInclude = PendingTransactions
                .OrderByDescending(t => t.Fee)
                .Take(Math.Min(max, Math.Max(0, MaxTransactionsPerBlock - 1)))
                .ToList();
            var totalFees = transactionsToInclude.Sum(t => t.Fee);
            var totalTransactions = new List<Transaction>(transactionsToInclude)
            {
                new Transaction(
                    "COINBASE",
                    minerAddress,
                    GetMinerReward() + totalFees,
                    tokenSymbol: "MAIN")
            };

            var previousBlock = Chain.Last();
            var newBlock = new Block(previousBlock.Index + 1, totalTransactions, previousBlock.Hash);

            newBlock.Difficulty = Difficulty;

            _miningService.MineBlock(newBlock, Difficulty);
            Chain.Add(newBlock);

            _fileService.SaveChain(Chain);

            PendingTransactions.RemoveAll(t => transactionsToInclude.Contains(t));

            if (newBlock.Index % _adjustmentInterval == 0)
            {
                AdjustDifficulty();
            }

            return newBlock;
        }

        public decimal GetBalance(string address, string tokenSymbol)
        {
            return CalculateBalance(
                Chain.SelectMany(block => block.Transactions),
                address,
                tokenSymbol);
        }

        public decimal GetPendingBalance(string address, string tokenSymbol)
        {
            return GetBalance(address, tokenSymbol) +
                CalculateBalance(PendingTransactions, address, tokenSymbol);
        }

        private static decimal CalculateBalance(
            IEnumerable<Transaction> transactions,
            string address,
            string tokenSymbol)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                throw new ArgumentException(
                    "Address cannot be empty.",
                    nameof(address));
            }

            if (string.IsNullOrWhiteSpace(tokenSymbol))
            {
                throw new ArgumentException(
                    "Token symbol cannot be empty.",
                    nameof(tokenSymbol));
            }

            decimal balance = 0;
            var isMainBalance = string.Equals(
                tokenSymbol,
                "MAIN",
                StringComparison.OrdinalIgnoreCase);

            foreach (var transaction in transactions)
            {
                var isRequestedToken = string.Equals(
                    transaction.TokenSymbol,
                    tokenSymbol,
                    StringComparison.OrdinalIgnoreCase);

                if (isRequestedToken && transaction.From == address)
                {
                    balance -= transaction.Amount;
                }

                if (isRequestedToken && transaction.To == address)
                {
                    balance += transaction.Amount;
                }

                if (isMainBalance &&
                    transaction.From != "COINBASE" &&
                    transaction.Fee > 0)
                {
                    var feePayer = transaction.From == "MINT"
                        ? transaction.To
                        : transaction.From;

                    if (feePayer == address)
                    {
                        balance -= transaction.Fee;
                    }
                }
            }

            return balance;
        }

        private decimal GetMinerReward()
        {
            int halvings = Chain.Count / _halvingInterval;
            decimal currentReward = _initialReward / (decimal)Math.Pow(2, halvings);

            return currentReward < 1 ? 0 : currentReward;
        }

        public int GetTransactionConfirmations(string transactionId)
        {
            int confirmations = 0;

            foreach (var block in Chain)
            {
                if (block.Transactions.Any(t => t.Id == transactionId))
                {
                    confirmations = Chain.Count - block.Index;
                    break;
                }
            }

            return confirmations;
        }

        public bool TryAddBlockFromPeer(Block block)
        {
            var lastBlock = Chain.Last();

            if (block.Index != lastBlock.Index + 1)
            {
                return false;
            }

            if (block.PreviousHash != lastBlock.Hash)
            {
                return false;
            }

            if (block.Hash != _hashingService.ComputeHash(block))
            {
                return false;
            }

            if (!block.Hash.StartsWith(new string('0', block.Difficulty)))
            {
                return false;
            }

            foreach (var transaction in block.Transactions)
            {
                if (!_transactionService.ValidateTransaction(transaction).isValid)
                {
                    return false;
                }
            }

            Chain.Add(block);

            foreach (var transaction in block.Transactions)
            {
                PendingTransactions.RemoveAll(t => t.Id == transaction.Id);
            }

            _fileService.SaveChain(Chain);

            return true;
        }

        public void AddBlock(List<Transaction> data)
        {
            foreach (var transaction in data)
            {
                if (!_transactionService.ValidateTransaction(transaction).isValid)
                {
                    throw new Exception($"Invalid transaction from {transaction.From} to {transaction.To} for amount {transaction.Amount}");
                }
            }

            var previousBlock = Chain.Last();

            var newBlock = new Block(previousBlock.Index + 1, data, previousBlock.Hash);

            newBlock.Difficulty = Difficulty;

            _miningService.MineBlock(newBlock, Difficulty);

            Chain.Add(newBlock);

            _fileService.SaveChain(Chain);

            if (newBlock.Index % _adjustmentInterval == 0)
            {
                AdjustDifficulty();
            }
        }

        private void AdjustDifficulty() 
        {
            var recentBlock = Chain.Where(x => x.Index > 0).TakeLast(_adjustmentInterval).ToList();

            if (recentBlock.Count == 0) return;

            double averageTime = recentBlock.Average(x => (x.Timestamp - Chain[x.Index - 1].Timestamp).TotalSeconds);

            if(averageTime < _targetBlockTime) 
            {
                Difficulty++;
            }
            else if (averageTime > _targetBlockTime) 
            {
                Difficulty = Math.Max(1, Difficulty - 1);
            }
        }

        public bool IsChainValid() 
        {
            for (int i = 1; i < Chain.Count; i++)
            {
                var currentBlock = Chain[i];
                var previousBlock = Chain[i - 1];

                if(currentBlock.Hash != _hashingService.ComputeHash(currentBlock)) 
                {
                    return false;
                }
                if(currentBlock.PreviousHash != previousBlock.Hash) 
                {
                    return false;
                }
                if(!currentBlock.Hash.StartsWith(new string('0', currentBlock.Difficulty))) 
                {
                    return false;
                }
            }

            return true;
        }

        public bool IsChainValid(List<Block> chain)
        {
            for (int i = 0; i < chain.Count; i++)
            {
                var currentBlock = chain[i];
                var previousBlock = i > 0 ? chain[i - 1] : null;

                if (currentBlock.Hash != _hashingService.ComputeHash(currentBlock))
                {
                    return false;
                }

                if (previousBlock != null && currentBlock.PreviousHash != previousBlock.Hash)
                {
                    return false;
                }

                if (!currentBlock.Hash.StartsWith(new string('0', currentBlock.Difficulty)))
                {
                    return false;
                }
            }

            return true;
        }

        public bool ResolveConflicts(List<Block> peerChain)
        {
            if (peerChain.Count > Chain.Count &&
                IsChainValid(peerChain) &&
                peerChain.Sum(b => b.Difficulty) > Chain.Sum(b => b.Difficulty))
            {
                Chain = peerChain;
                _fileService.SaveChain(Chain);
                return true;
            }

            return false;
        }

        public int GetCorruptedBlockIndex() 
        {
            for (int i = 1; i < Chain.Count; i++) 
            {
                var currentBlock = Chain[i];
                var previousBlock = Chain[i - 1];

                if(currentBlock.Hash != _hashingService.ComputeHash(currentBlock)) 
                {
                    return i;
                }
                if(currentBlock.PreviousHash != previousBlock.Hash) 
                {
                    return i;
                }
            }

            return -1;
        }

        public void HackTheChain(int index) 
        {
            if (index == 0) index = 1;

            for (int i = index; i < Chain.Count; i++) 
            {
                var currentBlock = Chain[i];
                var previousBlock = Chain[i - 1];

                currentBlock.Hash = _hashingService.ComputeHash(currentBlock);
                currentBlock.PreviousHash = previousBlock.Hash;
            }
        }
    }
}
