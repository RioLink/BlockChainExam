using BlockChainExam.Models;
using System.Text.Json;

namespace BlockChainExam.Services
{
    public class FileService
    {
        private readonly string _chainFilePath;

        public FileService(int port)
        {
            _chainFilePath = Path.Combine(AppContext.BaseDirectory, $"blockchain_{port}.json");
        }

        public void SaveChain(List<Block> chain)
        {
            var json = JsonSerializer.Serialize(chain);
            File.WriteAllText(_chainFilePath, json);
        }

        public List<Block> LoadChain()
        {
            if (File.Exists(_chainFilePath))
            {
                var json = File.ReadAllText(_chainFilePath);
                var chain = JsonSerializer.Deserialize<List<Block>>(json);

                if (chain != null)
                {
                    foreach (var transaction in chain.SelectMany(block => block.Transactions))
                    {
                        if (string.IsNullOrWhiteSpace(transaction.TokenSymbol))
                        {
                            transaction.TokenSymbol = "MAIN";
                        }
                    }

                    return chain;
                }
            }

            return new List<Block>();
        }
    }
}
