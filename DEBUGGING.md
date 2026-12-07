# Debugging Log

Real bugs found while building LoanDesk. Each entry records the symptom, how it was investigated, the root cause, the fix, and the regression test that stops it coming back.

| ID | Title | Found in | Status |
|----|-------|----------|--------|
| BUG-001 | Supporting documents could exist without an application | EF Core migration review | Fixed |

---

## BUG-001 – Supporting documents could exist without an application

**Found:** 2026-12-07, while reviewing the generated `InitialCreate` migration, before it was applied to any database.

**Symptom**
The generated migration created the `SupportingDocuments.LoanApplicationId` column as **nullable**:

```csharp
LoanApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
```

`AuditEntries.LoanApplicationId` was correctly `nullable: false`. A nullable foreign key means the database would accept a document row that belongs to no loan application. That would be an orphaned file record with no owner, which matters for both data integrity and access control.

**Investigation**
- Compared the two child tables in the migration. The only difference in configuration was that `AuditEntryConfiguration` declared the foreign key explicitly as `builder.Property<Guid>("LoanApplicationId")`, while `SupportingDocument` relied on `HasForeignKey("LoanApplicationId")` alone.
- The foreign key is a *shadow property* (it has no C# property on the entity). When EF Core creates a shadow foreign key by convention, it doesn't know whether the relationship is required, so it creates it as optional, which means a nullable column.

**Root cause**
The one-to-many relationship `LoanApplication → Documents` was never marked as required, so EF Core used its convention for shadow foreign keys: optional, therefore nullable.

**Fix**
Added `.IsRequired()` to both child relationships in `LoanApplicationConfiguration`. It's also added to the audit relationship, so the rule is stated explicitly rather than relying on the type of a shadow property. Then removed the unapplied migration (`dotnet ef migrations remove`) and generated it again. Both columns are now `nullable: false`.

**Regression test**
`ModelAndMigrationTests.Child_rows_require_a_parent_application` (in `tests/LoanDesk.IntegrationTests/Persistence`) checks that the foreign key of both `SupportingDocument` and `AuditEntry` is required. `Migrations_are_up_to_date_with_the_model` also fails if the configuration changes without a new migration. Removing `.IsRequired()` was confirmed to make both tests fail.

**Lesson**
Read generated code, including migrations, before applying it. Columns that are nullable when they shouldn't be are easy to miss and expensive to fix once data exists.
