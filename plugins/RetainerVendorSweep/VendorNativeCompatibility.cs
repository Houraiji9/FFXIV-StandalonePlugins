using System.Diagnostics;
using System.Security.Cryptography;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Event;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace RetainerVendorSweep;

// The sole image-relative address is a pointer comparison for the inspected global YesNoProxy.
// Never calls a private function or reads an unpublished field. See docs/retainer-vendor-native.md.
internal sealed unsafe class VendorNativeCompatibility
{
    internal const string Version = "2026.11.25.0000.0000";
    internal const string ExecutableSha256 = "15A24E8E26491B0CD0CB210897B8CC3540B786CF9D982E4102F6681FEFDB3FB4";
    private readonly IDataManager data;
    private bool checkedImage;
    private string? imageError;
    internal nint SaleConfirmationReceiver { get; private set; }

    internal VendorNativeCompatibility(IDataManager data) => this.data = data;
    internal string? Check()
    {
        if(!data.GameData.Repositories.TryGetValue("ffxiv", out var repository) || repository.Version?.Trim() != Version)
            return $"直售仅适配客户端 {Version}，其他版本禁止原生操作。";
        if(sizeof(InventoryManager) != 0x3730 || sizeof(InventoryItem) != 0x48 || sizeof(AgentRetainer) != 0x68D0 ||
           sizeof(RetainerManager) != 0x310 || sizeof(ShopEventHandler) != 0x3298 || sizeof(ShopEventHandler.YesNoProxy) != 0x30)
            return "当前原生结构布局不匹配，禁止直售。";
        if(!checkedImage)
        {
            checkedImage = true;
            try
            {
                using var process = Process.GetCurrentProcess();
                var module = process.MainModule ?? throw new InvalidOperationException("Game module unavailable.");
                if(!string.Equals(Path.GetFileName(module.FileName), "ffxiv_dx11.exe", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Unexpected host executable.");
                using var file = File.OpenRead(module.FileName);
                if(Convert.ToHexString(SHA256.HashData(file)) != ExecutableSha256 || module.ModuleMemorySize <= 0x28C7F60)
                    throw new InvalidOperationException("Game executable does not match the inspected build.");
                SaleConfirmationReceiver = module.BaseAddress + 0x28C7F00;
                // File SHA alone does not establish that the mapped receiver still has the inspected vtable.
                if(*(nint*)SaleConfirmationReceiver != module.BaseAddress + 0x22CF738)
                    throw new InvalidOperationException("Shop confirmation receiver vtable differs.");
            }
            catch(Exception ex) { imageError = $"游戏本体未通过固定版本校验（{ex.GetType().Name}），禁止直售。"; }
        }
        return imageError;
    }
}
