using BillingManagementSystem.Application.Dtos.BranchTable;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services
{
    public class BranchTableService
    {
        private readonly IBranchTableRepository _branchTableRepository;
        private readonly IBranchRepository _branchRepository;

        public BranchTableService(IBranchTableRepository branchTableRepository, IBranchRepository branchRepository)
        {
            _branchTableRepository = branchTableRepository;
            _branchRepository = branchRepository;
        }

        public async Task<BranchTableListDto?> GetTablesByBranchIdAsync(int branchId)
        {
            var branch = await _branchRepository.GetByIdAsync(branchId);
            if (branch == null) return null;

            var tables = await _branchTableRepository.GetByBranchIdAsync(branchId);
            var tableList = tables.ToList();

            // Auto-create tables if branch has more TableCount than existing records
            if (tableList.Count < branch.TableCount)
            {
                for (int i = tableList.Count + 1; i <= branch.TableCount; i++)
                {
                    var table = new BranchTable
                    {
                        BranchId = branchId,
                        TableNo = $"T{i}",
                        TableName = $"T{i}",
                        TableType = "Dine in"
                    };
                    await _branchTableRepository.AddAsync(table);
                    tableList.Add(table);
                }
            }

            // Limit to Branch.TableCount
            var displayList = tableList.Take(branch.TableCount).ToList();

            return new BranchTableListDto
            {
                BranchId = branch.Id,
                BranchName = branch.BranchName,
                TableCount = displayList.Count,
                Tables = displayList.Select(t => new BranchTableDto
                {
                    Id = t.Id,
                    BranchId = t.BranchId,
                    TableNo = t.TableNo,
                    TableName = string.IsNullOrEmpty(t.TableName) ? t.TableNo : t.TableName,
                    TableType = t.TableType
                }).ToList()
            };
        }

        public async Task<BranchTableDto?> UpdateTableAsync(int id, UpdateBranchTableDto dto)
        {
            var table = await _branchTableRepository.GetByIdAsync(id);
            if (table == null) return null;

            if (dto.TableName != null)
                table.TableName = dto.TableName;

            if (dto.TableType != null)
                table.TableType = dto.TableType;

            await _branchTableRepository.UpdateAsync(table);

            return new BranchTableDto
            {
                Id = table.Id,
                BranchId = table.BranchId,
                TableNo = table.TableNo,
                TableName = table.TableName,
                TableType = table.TableType
            };
        }
    }
}
