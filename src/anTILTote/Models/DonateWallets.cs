namespace AnTiltOte.Models;

public sealed class DonateLinkEntry
{
    public string Platform { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;

    public bool IsConfigured()
    {
        if (string.IsNullOrWhiteSpace(Url))
        {
            return false;
        }

        string trimmed = Url.Trim();
        if (trimmed.Contains("SEU_PERFIL", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("YOUR_PROFILE", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("SUA_URL", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("SUA_CARTEIRA", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("PLACEHOLDER", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri)
            && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class DonateWalletEntry
{
    public string Network { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;

    public bool IsConfigured()
    {
        if (string.IsNullOrWhiteSpace(Address))
        {
            return false;
        }

        string trimmed = Address.Trim();
        if (trimmed.Contains("SUA_CARTEIRA", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("YOUR_WALLET", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("PLACEHOLDER", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("NONE", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return trimmed.Length >= 16;
    }
}

public sealed class DonateWalletsConfig
{
    public string Note { get; set; } = "Opcional: preencha apenas os links (LivePix / Ko-fi) ou carteiras cripto que desejar exibir com QR Code no modal '1 BB pro Capilé'. Entradas com SEU_PERFIL_AQUI ou SUA_CARTEIRA_AQUI ficam ocultas.";
    public List<DonateLinkEntry> Links { get; set; } = [];
    public List<DonateWalletEntry> Wallets { get; set; } = [];

    public IReadOnlyList<DonateLinkEntry> GetActiveLinks() =>
        (Links ?? [])
            .Where(static l => l is not null && !string.IsNullOrWhiteSpace(l.Platform) && l.IsConfigured())
            .ToList();

    public IReadOnlyList<DonateWalletEntry> GetActiveWallets() =>
        (Wallets ?? [])
            .Where(static w => w is not null && !string.IsNullOrWhiteSpace(w.Network) && w.IsConfigured())
            .ToList();

    /// <summary>
    /// Built-in official 1 BB tip options compiled directly into the signed/hashed binary.
    /// Prevents third-party tampering via external editable JSON files alongside the executable.
    /// </summary>
    public static DonateWalletsConfig CreateOfficialBuiltIn() => new()
    {
        Note = "Built-in official tip links and crypto addresses (100% optional, offline QR generation).",
        Links =
        [
            new DonateLinkEntry { Platform = "LivePix (Pix BR)", Url = "https://livepix.gg/antiltote", Note = "Pix instantâneo · Brasil" },
            new DonateLinkEntry { Platform = "Ko-fi (Global)", Url = "https://ko-fi.com/antiltote", Note = "0% platform fee · Card / Apple Pay" }
        ],
        Wallets =
        [
            new DonateWalletEntry { Network = "Bitcoin (BTC)", Symbol = "BTC", Address = "bc1qpnxwyt67flad8eywrlhrgvfzncnmu30v83nxan", Note = "Bitcoin SegWit" },
            new DonateWalletEntry { Network = "USDT / USDC (Tron · TRC-20)", Symbol = "USDT-TRC20", Address = "TDpc7W1VNGWb8FkTHgiUopygdH3dKMGE7n", Note = "Tron Network" },
            new DonateWalletEntry { Network = "USDT / USDC (Solana · SPL)", Symbol = "SOL / USDC", Address = "ApGtQtbscdNHdKsU5pmosbiETvnFzrpzPitCb5TcD9BB", Note = "Solana · instant" },
            new DonateWalletEntry { Network = "USDT / USDC (Base)", Symbol = "USDC-BASE", Address = "0xdbDc402188093cdee47Db43c4C3E813CEd9C5745", Note = "Base L2" },
            new DonateWalletEntry { Network = "USDT / USDC (BNB · BEP-20)", Symbol = "USDT-BEP20", Address = "0xdbDc402188093cdee47Db43c4C3E813CEd9C5745", Note = "BNB Smart Chain" },
            new DonateWalletEntry { Network = "USDT / USDC (Polygon)", Symbol = "USDC-POL", Address = "0xdbDc402188093cdee47Db43c4C3E813CEd9C5745", Note = "Polygon PoS" },
            new DonateWalletEntry { Network = "Ethereum (ETH · ERC-20)", Symbol = "ETH", Address = "0xdbDc402188093cdee47Db43c4C3E813CEd9C5745", Note = "Ethereum" },
            new DonateWalletEntry { Network = "USDT / USDC (Ethereum · ERC-20)", Symbol = "USDT-ERC20", Address = "0xdbDc402188093cdee47Db43c4C3E813CEd9C5745", Note = "Ethereum ERC-20" }
        ]
    };

    public static DonateWalletsConfig CreateDefaultTemplate() => new()
    {
        Note = "Opcional: substitua SEU_PERFIL_AQUI / SUA_CARTEIRA_AQUI apenas nas opções que quiser exibir (cada opção preenchida gera QR Code automático 100% offline!). Entradas não preenchidas ficam ocultas.",
        Links =
        [
            new DonateLinkEntry { Platform = "LivePix (Pix BR)", Url = "https://livepix.gg/SEU_PERFIL_AQUI", Note = "Pix instantâneo · maior credibilidade BR" },
            new DonateLinkEntry { Platform = "Ko-fi (Global)", Url = "https://ko-fi.com/SEU_PERFIL_AQUI", Note = "0% taxa da plataforma · PayPal / Cartão" }
        ],
        Wallets =
        [
            new DonateWalletEntry { Network = "Bitcoin (BTC)", Symbol = "BTC", Address = "SUA_CARTEIRA_AQUI", Note = "Rede Bitcoin" },
            new DonateWalletEntry { Network = "Ethereum (ETH)", Symbol = "ETH", Address = "SUA_CARTEIRA_AQUI", Note = "ERC-20" },
            new DonateWalletEntry { Network = "Litecoin (LTC)", Symbol = "LTC", Address = "SUA_CARTEIRA_AQUI", Note = "Taxa centavos" },
            new DonateWalletEntry { Network = "USDT / USDC (Tron · TRC-20)", Symbol = "USDT-TRC20", Address = "SUA_CARTEIRA_AQUI", Note = "Rede Tron" },
            new DonateWalletEntry { Network = "USDT / USDC (BNB · BEP-20)", Symbol = "USDT-BEP20", Address = "SUA_CARTEIRA_AQUI", Note = "BNB Smart Chain" },
            new DonateWalletEntry { Network = "USDT / USDC (Base)", Symbol = "USDC-BASE", Address = "SUA_CARTEIRA_AQUI", Note = "Rede Base L2 · taxa quase zero" },
            new DonateWalletEntry { Network = "USDT / USDC (Solana)", Symbol = "USDC-SOL", Address = "SUA_CARTEIRA_AQUI", Note = "Instantânea" },
            new DonateWalletEntry { Network = "USDT / USDC (Polygon)", Symbol = "USDC-POL", Address = "SUA_CARTEIRA_AQUI", Note = "Polygon PoS" },
            new DonateWalletEntry { Network = "USDT / USDC (Ethereum)", Symbol = "USDT-ERC20", Address = "SUA_CARTEIRA_AQUI", Note = "ERC-20" }
        ]
    };
}
