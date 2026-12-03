using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BillingManagementSystem.Api.Hubs
{
    [Authorize]
    public class OrderHub : Hub
    {
        /// <summary>
        /// Admin calls this after connecting to join their branch group.
        /// Group name: "branch-{branchId}"
        /// </summary>
        public async Task JoinBranch(int branchId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"branch-{branchId}");
        }

        /// <summary>
        /// Admin calls this on logout / disconnect to leave the group.
        /// </summary>
        public async Task LeaveBranch(int branchId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"branch-{branchId}");
        }
    }
}
