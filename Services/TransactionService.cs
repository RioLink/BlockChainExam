using BlockChainExam.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BlockChainExam.Services
{
    public class TransactionService
    {
        private readonly WalletService _walletService;

        public TransactionService(WalletService walletService)
        {
            _walletService = walletService;
        }

        public Transaction CreateTransaction(
            Wallet sender,
            string to,
            decimal amount,
            decimal fee = 0,
            string tokenSymbol = "MAIN")
        {
            var tx = new Transaction(sender.Address, to, amount, fee, tokenSymbol);

            tx.SenderPublicKey = sender.PublicKey;
            tx.Signature = sender.Sign(tx.GetDataToSign());

            if (ValidateTransaction(tx).isValid)
            {
                return tx;
            }
            else
            {
                throw new ArgumentException("Invalid transaction data.");
            }
        }

        public Transaction CreateMintTransaction(
            Wallet owner,
            string tokenSymbol,
            decimal amount,
            decimal fee = 0)
        {
            var transaction = new Transaction(
                "MINT",
                owner.Address,
                amount,
                fee,
                tokenSymbol);

            transaction.SenderPublicKey = owner.PublicKey;
            transaction.Signature = owner.Sign(transaction.GetDataToSign());

            var validation = ValidateTransaction(transaction);
            if (!validation.isValid)
            {
                throw new ArgumentException(validation.errorMessage);
            }

            return transaction;
        }

        public (bool isValid, string errorMessage) ValidateTransaction(Transaction transaction)
        {
            if (transaction.From == "COINBASE")
            {
                return string.Equals(
                    transaction.TokenSymbol,
                    "MAIN",
                    StringComparison.OrdinalIgnoreCase)
                    ? (true, string.Empty)
                    : (false, "Mining rewards must use the MAIN token.");
            }

            if (string.IsNullOrWhiteSpace(transaction.From))
            {
                return (false, "Sender address is required.");
            }

            if (string.IsNullOrWhiteSpace(transaction.To))
            {
                return (false, "Recipient address is required.");
            }

            if (string.IsNullOrWhiteSpace(transaction.TokenSymbol))
            {
                return (false, "Token symbol is required.");
            }

            if (transaction.TokenSymbol.Length > 32 ||
                transaction.TokenSymbol.Any(character =>
                    !char.IsLetterOrDigit(character) && character != '_'))
            {
                return (false, "Token symbol may contain only letters, digits, and underscore.");
            }

            if (transaction.From == "MINT" &&
                transaction.TokenSymbol.Equals("MAIN", StringComparison.OrdinalIgnoreCase))
            {
                return (false, "The MAIN token cannot be minted.");
            }

            if (transaction.Amount <= 0)
            {
                return (false, "Amount must be greater than zero.");
            }

            if (transaction.Fee < 0)
            {
                return (false, "Fee cannot be negative.");
            }

            if (transaction.SenderPublicKey == null || transaction.Signature == null)
            {
                return (false, "Transaction must be signed with a valid signature.");
            }

            bool signatureValid = _walletService.VerifySignature(
                transaction.GetDataToSign(),
                transaction.Signature,
                transaction.SenderPublicKey
            );

            if (!signatureValid)
            {
                return (false, "Invalid transaction signature.");
            }

            var signerAddress = _walletService.GetAddress(transaction.SenderPublicKey);
            var expectedSignerAddress = transaction.From == "MINT"
                ? transaction.To
                : transaction.From;

            if (signerAddress != expectedSignerAddress)
            {
                return (false, "The signing key does not match the transaction address.");
            }

            return (true, string.Empty);
        }
    }
}
