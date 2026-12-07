# Debugging Log

Real bugs found while building LoanDesk. Each entry records the symptom, how it was investigated, the root cause, the fix, and the regression test that stops it coming back.

| ID | Title | Found in | Status |
|----|-------|----------|--------|
| BUG-001 | Supporting documents could exist without an application | EF Core migration review | Fixed |
| BUG-002 | Deleting a document failed with 500 when the upload folder did not exist | Storage unit test | Fixed |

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

---

## BUG-002 – Deleting a document failed with 500 when the upload folder did not exist

**Found:** 2026-12-07, by the new test `LocalDiskDocumentStorageTests.Deleting_a_missing_file_is_not_an_error`, written in the same step as the storage code.

**Symptom**
The test expected `DeleteAsync` to do nothing for a file that does not exist. Instead it threw:

```
System.IO.DirectoryNotFoundException : Could not find a part of the path
'...\loandesk-storage-tests\d1aab776...\40ace27c....pdf'.
   at System.IO.FileSystem.DeleteFile(String fullPath)
   at LoanDesk.Infrastructure.Storage.LocalDiskDocumentStorage.DeleteAsync(...)
```

**Investigation**
- The test's storage folder had never been created, because no file had been saved yet.
- The code assumed (and its comment said) that `File.Delete` ignores missing files. Per the .NET documentation that is only half true: a missing **file** is ignored, but a missing **directory** in the path throws `DirectoryNotFoundException`.
- Impact in the real flow: `DeleteDocumentAsync` saves the database change **first** and deletes the file **afterwards**. On a fresh server, or after the upload folder was lost (for example a new Azure instance without persistent storage), the database delete would succeed and the request would still end in a 500 error. The user would see an error for an action that had in fact worked. The compensating delete after a failed upload could hit the same exception and hide the original database error.

**Root cause**
The code relied on a wrong assumption about `File.Delete`'s behaviour, and nothing tested the "folder does not exist" case.

**Fix**
`DeleteAsync` now checks `File.Exists(path)` before deleting. `File.Exists` returns false for a missing folder too, so "already gone" is treated as success in both cases. The misleading comment is corrected and points to this entry.

**Regression test**
`Deleting_when_the_storage_folder_does_not_exist_is_not_an_error` asserts that the folder does not exist and that `DeleteAsync` completes. The original test now creates the folder first, so the two cases (missing file, missing folder) are tested separately.

**Lesson**
Write a test for every assumption in a comment, especially "this cannot fail". Edge cases at the file-system boundary (missing folders, permissions, existing files) are where code that looks correct fails in production.
