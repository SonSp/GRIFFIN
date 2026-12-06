using Griffin.Common.Networking;
using Griffin.Common.Proto;
using Griffin.Common.Protocol;
using Griffin.Common.Table;
using Griffin.GameServer.Services;

namespace Griffin.GameServer.Handlers
{
    public sealed class SystemHandler(ISystemUnlockService systemUnlocks) : SystemHandlerBase
    {
        public override void HandleSystemUnlocks(CS_SystemUnlocks request, Connection connection)
        {
            uint uid = connection.Account?.Uid ?? 0;
            connection.SendAutoEncrypted(systemUnlocks.BuildUnlocksMessage(uid));
        }
    }
}
