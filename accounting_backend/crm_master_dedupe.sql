-- Cleanup script for duplicate CRM masters before applying unique indexes.
-- Safe to run multiple times.

SET NOCOUNT ON;

IF OBJECT_ID('tempdb..#LeadStageMap') IS NOT NULL DROP TABLE #LeadStageMap;
SELECT
    Id,
    StoreId,
    StageName,
    UPPER(LTRIM(RTRIM(StageName))) AS StageKey,
    ROW_NUMBER() OVER (PARTITION BY StoreId, UPPER(LTRIM(RTRIM(StageName))) ORDER BY Id) AS RowNum,
    MIN(Id) OVER (PARTITION BY StoreId, UPPER(LTRIM(RTRIM(StageName)))) AS KeepId
INTO #LeadStageMap
FROM CrmLeadStages;

UPDATE l
SET l.LeadStageId = m.KeepId
FROM CrmLeads l
INNER JOIN #LeadStageMap m ON l.LeadStageId = m.Id
WHERE m.RowNum > 1;

UPDATE s
SET s.StageName = LTRIM(RTRIM(s.StageName))
FROM CrmLeadStages s
WHERE s.StageName <> LTRIM(RTRIM(s.StageName));

DELETE s
FROM CrmLeadStages s
INNER JOIN #LeadStageMap m ON s.Id = m.Id
WHERE m.RowNum > 1;

IF OBJECT_ID('tempdb..#PriorityMap') IS NOT NULL DROP TABLE #PriorityMap;
SELECT
    Id,
    StoreId,
    PriorityName,
    ROW_NUMBER() OVER (PARTITION BY StoreId, PriorityName ORDER BY Id) AS RowNum,
    MIN(Id) OVER (PARTITION BY StoreId, PriorityName) AS KeepId
INTO #PriorityMap
FROM CrmLeadPriorities;

UPDATE l
SET l.PriorityId = m.KeepId
FROM CrmLeads l
INNER JOIN #PriorityMap m ON l.PriorityId = m.Id
WHERE m.RowNum > 1;

DELETE p
FROM CrmLeadPriorities p
INNER JOIN #PriorityMap m ON p.Id = m.Id
WHERE m.RowNum > 1;

IF OBJECT_ID('tempdb..#ProposalStageMap') IS NOT NULL DROP TABLE #ProposalStageMap;
SELECT
    Id,
    StoreId,
    StageName,
    UPPER(LTRIM(RTRIM(StageName))) AS StageKey,
    ROW_NUMBER() OVER (PARTITION BY StoreId, UPPER(LTRIM(RTRIM(StageName))) ORDER BY Id) AS RowNum,
    MIN(Id) OVER (PARTITION BY StoreId, UPPER(LTRIM(RTRIM(StageName)))) AS KeepId
INTO #ProposalStageMap
FROM CrmProposalStages;

UPDATE p
SET p.ProposalStageId = m.KeepId
FROM CrmProposals p
INNER JOIN #ProposalStageMap m ON p.ProposalStageId = m.Id
WHERE m.RowNum > 1;

UPDATE s
SET s.StageName = LTRIM(RTRIM(s.StageName))
FROM CrmProposalStages s
WHERE s.StageName <> LTRIM(RTRIM(s.StageName));

DELETE s
FROM CrmProposalStages s
INNER JOIN #ProposalStageMap m ON s.Id = m.Id
WHERE m.RowNum > 1;
