using BlockChainExam.Models;
using BlockChainExam.Services;
using System.Globalization;

var walletService = new WalletService();
var walletKeystoreService = new WalletKeystoreService();
var wallet = SelectWallet(walletService, walletKeystoreService);

var myPort = ReadPort("Enter port for P2P network for own node:");
var nodePort = ReadPort("Enter port for neighboring node:");

var blockChain = new BlockChainService(new FileService(myPort));
var displayService = new BlockChainDisplayService();
var transactionService = new TransactionService(walletService);
var explorerService = new BlockchainExplorerService(blockChain);
var p2pNetworkService = new P2PNetworkService(
    myPort,
    blockChain,
    new List<PeerInfo> { new("localhost", nodePort) });

while (true)
{
    Console.WriteLine();
    Console.WriteLine($"Wallet: {wallet.Name}");
    Console.WriteLine($"Address: {wallet.Address}");
    Console.WriteLine("BlockChain Menu:");
    Console.WriteLine("0. Connect to P2P network");
    Console.WriteLine("1. Send transaction");
    Console.WriteLine("2. Mine pending transactions");
    Console.WriteLine("3. Display blockchain");
    Console.WriteLine("4. Show all balances");
    Console.WriteLine("5. Mint custom token");
    Console.WriteLine("6. View wallet history");
    Console.WriteLine("7. Find block by TxID");
    Console.WriteLine("8. Find transaction by TxID");
    Console.WriteLine("9. Show transaction confirmations");
    Console.WriteLine("10. Show miner fees");
    Console.WriteLine("11. Exit");
    Console.Write("Choose an option: ");

    var choice = Console.ReadLine();

    if (!Console.IsOutputRedirected)
    {
        Console.Clear();
    }

    switch (choice)
    {
        case "0":
            p2pNetworkService.Start();
            Console.WriteLine("P2P Network started.");

            var getChainMessage = new P2PMessage("REQUEST_CHAIN", "");
            await p2pNetworkService.BroadcastMessageAsync(getChainMessage);
            break;

        case "1":
            try
            {
                Console.Write("Recipient address: ");
                var recipientAddress = ReadRequiredValue("Recipient address");
                var tokenSymbol = ReadTokenSymbol();
                var amount = ReadDecimal("Amount: ", allowZero: false);
                var fee = ReadDecimal("Fee in MAIN: ", allowZero: true);

                var transaction = transactionService.CreateTransaction(
                    wallet,
                    recipientAddress,
                    amount,
                    fee,
                    tokenSymbol);

                blockChain.AddTransaction(transaction);
                Console.WriteLine($"Transaction added. ID: {transaction.Id}");
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
            break;

        case "2":
            var block = blockChain.MinePendingTransactions(wallet.Address);
            await p2pNetworkService.BroadcastBlockAsync(block);
            Console.WriteLine();
            Console.WriteLine($"Block {block.Index} mined.");
            break;

        case "3":
            displayService.PrintBlockChain(blockChain.Chain);
            displayService.PrintChainValidity(blockChain.IsChainValid());
            break;

        case "4":
            var balances = explorerService.GetAllBalances(wallet.Address);
            Console.WriteLine(string.Join(
                ", ",
                balances.Select(balance =>
                    $"{balance.Key}: {balance.Value}")));
            break;

        case "5":
            try
            {
                var tokenSymbol = ReadTokenSymbol();
                var amount = ReadDecimal("Amount to mint: ", allowZero: false);
                var fee = ReadDecimal("Fee in MAIN: ", allowZero: true);

                var mintTransaction = transactionService.CreateMintTransaction(
                    wallet,
                    tokenSymbol,
                    amount,
                    fee);

                blockChain.AddTransaction(mintTransaction);
                Console.WriteLine(
                    $"Mint transaction added. ID: {mintTransaction.Id}");
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
            break;

        case "6":
            var history = explorerService.GetTransactionHistory(wallet.Address);

            if (history.Count == 0)
            {
                Console.WriteLine("No transactions found.");
            }
            else
            {
                foreach (var transaction in history)
                {
                    Console.WriteLine(transaction);
                }
            }
            break;

        case "7":
            Console.Write("Transaction ID: ");
            var blockTransactionId = Console.ReadLine() ?? string.Empty;

            try
            {
                var foundBlock = explorerService.FindBlockByTransactionId(
                    blockTransactionId);
                Console.WriteLine($"Block index: {foundBlock.Index}");
                Console.WriteLine($"Block hash: {foundBlock.Hash}");
            }
            catch (Exception ex) when (
                ex is KeyNotFoundException or ArgumentException)
            {
                Console.WriteLine(ex.Message);
            }
            break;

        case "8":
            Console.Write("Transaction ID: ");
            var transactionId = Console.ReadLine() ?? string.Empty;

            try
            {
                Console.WriteLine(
                    explorerService.FindTransactionById(transactionId));
            }
            catch (Exception ex) when (
                ex is KeyNotFoundException or ArgumentException)
            {
                Console.WriteLine(ex.Message);
            }
            break;

        case "9":
            Console.Write("Transaction ID: ");
            var confirmationTransactionId = Console.ReadLine() ?? string.Empty;
            Console.WriteLine(
                $"Confirmations: {blockChain.GetTransactionConfirmations(confirmationTransactionId)}");
            break;

        case "10":
            Console.WriteLine(
                $"Total fees earned: {explorerService.GetTotalFeesEarned(wallet.Address)} MAIN");
            break;

        case "11":
            return;

        default:
            Console.WriteLine("Invalid option. Please try again.");
            break;
    }
}

static Wallet SelectWallet(
    WalletService walletService,
    WalletKeystoreService keystoreService)
{
    while (true)
    {
        Console.WriteLine("1. Create new wallet");
        Console.WriteLine("2. Load existing wallet");
        Console.Write("Choose an option: ");

        switch (Console.ReadLine())
        {
            case "1":
                return CreateWallet(walletService, keystoreService);

            case "2":
                if (keystoreService.GetWalletNames().Count == 0)
                {
                    Console.WriteLine(
                        "No saved wallets found. Create a new wallet.");
                    break;
                }

                return LoadWallet(keystoreService);

            default:
                Console.WriteLine("Invalid option.");
                break;
        }
    }
}

static Wallet CreateWallet(
    WalletService walletService,
    WalletKeystoreService keystoreService)
{
    while (true)
    {
        Console.Write("Wallet name: ");
        var name = ReadRequiredValue("Wallet name");

        if (keystoreService.WalletExists(name))
        {
            Console.WriteLine($"Wallet '{name}' already exists.");
            continue;
        }

        Console.Write("Create password: ");
        var password = ReadPassword();
        Console.Write("Repeat password: ");
        var repeatedPassword = ReadPassword();

        if (password != repeatedPassword)
        {
            Console.WriteLine("Passwords do not match.");
            continue;
        }

        var wallet = walletService.CreateWallet(name);
        keystoreService.SaveWallet(wallet, password);
        Console.WriteLine($"Wallet '{name}' created and saved.");
        return wallet;
    }
}

static Wallet LoadWallet(WalletKeystoreService keystoreService)
{
    while (true)
    {
        var walletNames = keystoreService.GetWalletNames();

        Console.WriteLine($"Saved wallets: {string.Join(", ", walletNames)}");
        Console.Write("Wallet name: ");
        var name = ReadRequiredValue("Wallet name");

        if (!keystoreService.WalletExists(name))
        {
            Console.WriteLine($"Wallet '{name}' was not found.");
            continue;
        }

        Console.Write("Password: ");
        var password = ReadPassword();

        try
        {
            var wallet = keystoreService.LoadWallet(name, password);
            Console.WriteLine($"Wallet '{name}' loaded.");
            return wallet;
        }
        catch (Exception ex) when (ex.Message == "Невірний пароль")
        {
            Console.WriteLine(ex.Message);
        }
    }
}

static string ReadTokenSymbol()
{
    Console.Write("Token symbol only (for example, ITSTEP_COIN): ");
    var input = ReadRequiredValue("Token symbol");
    var parts = input.Split(
        ' ',
        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    var tokenSymbol = parts[^1].ToUpperInvariant();

    if (parts.Length > 1)
    {
        Console.WriteLine($"Using token symbol: {tokenSymbol}");
    }

    return tokenSymbol;
}

static decimal ReadDecimal(string prompt, bool allowZero)
{
    while (true)
    {
        Console.Write(prompt);
        var input = Console.ReadLine();

        if (decimal.TryParse(
                input,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var value) &&
            (allowZero ? value >= 0 : value > 0))
        {
            return value;
        }

        Console.WriteLine(
            allowZero
                ? "Enter a non-negative number."
                : "Enter a number greater than zero.");
    }
}

static int ReadPort(string prompt)
{
    while (true)
    {
        Console.WriteLine(prompt);

        if (int.TryParse(Console.ReadLine(), out var port) &&
            port is >= 1 and <= 65535)
        {
            return port;
        }

        Console.WriteLine("Port must be a number from 1 to 65535.");
    }
}

static string ReadRequiredValue(string fieldName)
{
    while (true)
    {
        var value = Console.ReadLine()?.Trim();

        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        Console.Write($"{fieldName} cannot be empty. Try again: ");
    }
}

static string ReadPassword()
{
    if (Console.IsInputRedirected)
    {
        return Console.ReadLine() ?? string.Empty;
    }

    var password = new System.Text.StringBuilder();

    while (true)
    {
        var key = Console.ReadKey(intercept: true);

        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            return password.ToString();
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (password.Length > 0)
            {
                password.Length--;
            }

            continue;
        }

        if (!char.IsControl(key.KeyChar))
        {
            password.Append(key.KeyChar);
        }
    }
}
