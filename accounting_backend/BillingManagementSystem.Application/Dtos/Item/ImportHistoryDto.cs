namespace BillingManagementSystem.Application.Dtos.Item
{
    public class ImportHistoryDto
    {
        public int Id { get; set; }
        public string BranchIds { get; set; } = "";
        public int TotalRows { get; set; }
        public int Imported { get; set; }
        public int Skipped { get; set; }
        public int Errors { get; set; }
        public string Source { get; set; } = "";
        public string? FileName { get; set; }
        public DateTime ImportedAt { get; set; }

        /// <summary>
        /// Number of items still linked to this import (items that a delete would remove).
        /// </summary>
        public int LinkedItemCount { get; set; }

        /// <summary>
        /// True when this import's items can be deleted. False for imports made before
        /// item tracking existed, or when all its items were already deleted.
        /// </summary>
        public bool CanDelete { get; set; }
    }

    public class DeleteImportResultDto
    {
        public int ImportHistoryId { get; set; }

        /// <summary>Item records deleted (one per item per branch)</summary>
        public int DeletedCount { get; set; }

        /// <summary>Items kept because they are already used in sales, purchases, KOT, etc.</summary>
        public int SkippedInUseCount { get; set; }

        public List<string> SkippedInUseItems { get; set; } = new();

        /// <summary>True when the import history record itself was removed (all its items deleted)</summary>
        public bool HistoryDeleted { get; set; }

        public string Message { get; set; } = "";
    }
}
