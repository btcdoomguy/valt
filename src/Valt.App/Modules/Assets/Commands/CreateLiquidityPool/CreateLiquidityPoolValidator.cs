using System.Numerics;
using Valt.App.Kernel.Validation;
using Valt.Core.Modules.Assets;

namespace Valt.App.Modules.Assets.Commands.CreateLiquidityPool;

internal sealed class CreateLiquidityPoolValidator : IValidator<CreateLiquidityPoolCommand>
{
    private const int MaxNameLength = 100;

    public ValidationResult Validate(CreateLiquidityPoolCommand instance)
    {
        var builder = new ValidationResultBuilder();

        builder.AddErrorIfNullOrWhiteSpace(instance.Name, nameof(instance.Name), "Asset name is required.");
        if (instance.Name?.Length > MaxNameLength)
            builder.AddError(nameof(instance.Name), $"Asset name cannot exceed {MaxNameLength} characters.");

        ValidatePoolFields(
            instance.Protocol,
            instance.Network,
            instance.PositionTokenId,
            instance.CurrencyCode,
            instance.CustomRpcUrl,
            instance.InitialDepositValue,
            instance.InitialToken0Amount,
            instance.InitialToken1Amount,
            instance.RealizedFeesValue,
            builder,
            prefix: string.Empty);

        return builder.Build();
    }

    internal static void ValidatePoolFields(
        LiquidityPoolProtocol protocol,
        LiquidityPoolNetwork network,
        string? positionTokenId,
        string? currencyCode,
        string? customRpcUrl,
        decimal? initialDepositValue,
        decimal? initialToken0Amount,
        decimal? initialToken1Amount,
        decimal realizedFeesValue,
        ValidationResultBuilder builder,
        string prefix)
    {
        if (!Enum.IsDefined(protocol))
            builder.AddError($"{prefix}Protocol", "Unsupported liquidity pool protocol.");

        if (!Enum.IsDefined(network))
            builder.AddError($"{prefix}Network", "Unsupported liquidity pool network.");

        if (Enum.IsDefined(protocol) && Enum.IsDefined(network))
        {
            var compatibilityError = ValidateProtocolNetwork(protocol, network);
            if (compatibilityError is not null)
                builder.AddError($"{prefix}Network", compatibilityError);
        }

        if (string.IsNullOrWhiteSpace(positionTokenId) ||
            !BigInteger.TryParse(positionTokenId.Trim(), out var parsedId) ||
            parsedId < 0)
        {
            builder.AddError($"{prefix}PositionTokenId", "Position NFT ID must be a valid non-negative integer.");
        }

        builder.AddErrorIfNullOrWhiteSpace(currencyCode, $"{prefix}CurrencyCode", "Currency code is required.");

        if (!string.IsNullOrWhiteSpace(customRpcUrl) &&
            (!Uri.TryCreate(customRpcUrl.Trim(), UriKind.Absolute, out var uri) ||
             (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
        {
            builder.AddError($"{prefix}CustomRpcUrl", "Custom RPC URL must be a valid http or https URL.");
        }

        if (initialDepositValue is < 0)
            builder.AddError($"{prefix}InitialDepositValue", "Initial deposit value cannot be negative.");

        if (initialToken0Amount is < 0)
            builder.AddError($"{prefix}InitialToken0Amount", "Initial token 0 amount cannot be negative.");

        if (initialToken1Amount is < 0)
            builder.AddError($"{prefix}InitialToken1Amount", "Initial token 1 amount cannot be negative.");

        if (realizedFeesValue < 0)
            builder.AddError($"{prefix}RealizedFeesValue", "Realized fees value cannot be negative.");
    }

    private static string? ValidateProtocolNetwork(LiquidityPoolProtocol protocol, LiquidityPoolNetwork network)
    {
        return protocol switch
        {
            LiquidityPoolProtocol.UniswapV3 when network is not (LiquidityPoolNetwork.Base or LiquidityPoolNetwork.Ethereum or LiquidityPoolNetwork.Arbitrum or LiquidityPoolNetwork.Polygon or LiquidityPoolNetwork.Optimism)
                => "Uniswap V3 is only supported on Base, Ethereum, Arbitrum, Polygon, and Optimism.",
            LiquidityPoolProtocol.SushiSwapV3 when network is not (LiquidityPoolNetwork.Base or LiquidityPoolNetwork.Ethereum or LiquidityPoolNetwork.Arbitrum or LiquidityPoolNetwork.Polygon or LiquidityPoolNetwork.Optimism)
                => "SushiSwap V3 is only supported on Base, Ethereum, Arbitrum, Polygon, and Optimism.",
            LiquidityPoolProtocol.UniswapV4 when network is not (LiquidityPoolNetwork.Base or LiquidityPoolNetwork.Ethereum or LiquidityPoolNetwork.Arbitrum)
                => "Uniswap V4 is only supported on Base, Ethereum, and Arbitrum.",
            LiquidityPoolProtocol.PancakeSwapV3 when network is not (LiquidityPoolNetwork.Base or LiquidityPoolNetwork.Ethereum or LiquidityPoolNetwork.Arbitrum)
                => "PancakeSwap V3 is only supported on Base, Ethereum, and Arbitrum.",
            LiquidityPoolProtocol.AerodromeSlipstream when network != LiquidityPoolNetwork.Base
                => "Aerodrome Slipstream is only supported on Base.",
            LiquidityPoolProtocol.VelodromeSlipstream when network != LiquidityPoolNetwork.Optimism
                => "Velodrome Slipstream is only supported on Optimism.",
            LiquidityPoolProtocol.HyperSwapV3 when network != LiquidityPoolNetwork.HyperEvm
                => "HyperSwap V3 is only supported on HyperEVM.",
            _ => null
        };
    }
}
