using BlockChainExam.Models;

namespace BlockChainExam.Services
{
    public class BlockchainExplorerService
    {
        private readonly BlockChainService _blockChainService;

        public BlockchainExplorerService(BlockChainService blockChainService)
        {
            _blockChainService = blockChainService
                ?? throw new ArgumentNullException(nameof(blockChainService));
        }

        public Transaction FindTransactionById(string txId)
        {
            ValidateSearchValue(txId, nameof(txId));

            return GetAllTransactions()
                .FirstOrDefault(transaction => transaction.Id == txId)
                ?? throw new KeyNotFoundException($"Transaction '{txId}' was not found.");
        }

        public Block FindBlockByTransactionId(string txId)
        {
            ValidateSearchValue(txId, nameof(txId));

            return _blockChainService.Chain
                .FirstOrDefault(block =>
                    block.Transactions.Any(transaction => transaction.Id == txId))
                ?? throw new KeyNotFoundException(
                    $"Block containing transaction '{txId}' was not found.");
        }

        public List<Transaction> GetTransactionHistory(string address)
        {
            ValidateSearchValue(address, nameof(address));

            return GetAllTransactions()
                .Where(transaction =>
                    transaction.From == address ||
                    transaction.To == address)
                .OrderByDescending(transaction => transaction.TimeStamp)
                .ToList();
        }

        public decimal GetTotalFeesEarned(string minerAddress)
        {
            ValidateSearchValue(minerAddress, nameof(minerAddress));

            return _blockChainService.Chain
                .Where(block => block.Transactions.Any(transaction =>
                    transaction.From == "COINBASE" &&
                    transaction.To == minerAddress))
                .SelectMany(block => block.Transactions)
                .Where(transaction => transaction.From != "COINBASE")
                .Sum(transaction => transaction.Fee);
        }

        public Dictionary<string, decimal> GetAllBalances(string address)
        {
            ValidateSearchValue(address, nameof(address));

            var tokenSymbols = GetAllTransactions()
                .Where(transaction =>
                    transaction.From == address ||
                    transaction.To == address)
                .Select(transaction => transaction.TokenSymbol)
                .Where(tokenSymbol => !string.IsNullOrWhiteSpace(tokenSymbol))
                .Append("MAIN")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(tokenSymbol => tokenSymbol == "MAIN" ? 0 : 1)
                .ThenBy(tokenSymbol => tokenSymbol)
                .ToList();

            return tokenSymbols
                .Select(tokenSymbol => new
                {
                    TokenSymbol = tokenSymbol.ToUpperInvariant(),
                    Balance = _blockChainService.GetPendingBalance(
                        address,
                        tokenSymbol)
                })
                .Where(item => item.TokenSymbol == "MAIN" || item.Balance != 0)
                .ToDictionary(
                    item => item.TokenSymbol,
                    item => item.Balance,
                    StringComparer.OrdinalIgnoreCase);
        }

        private IEnumerable<Transaction> GetAllTransactions()
        {
            return _blockChainService.Chain
                .SelectMany(block => block.Transactions)
                .Concat(_blockChainService.PendingTransactions);
        }

        private static void ValidateSearchValue(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Search value cannot be empty.",
                    parameterName);
            }
        }
    }
}
