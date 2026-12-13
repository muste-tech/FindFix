using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FindFix.Migrations
{
    /// <inheritdoc />
    public partial class HardenUniquenessAndConcurrency : Migration
    {
        // Why this migration looks like raw SQL:
        //
        // 1. MySQL refuses to drop an index that backs a foreign key
        //    ("needed in a foreign key constraint"), so the FKs have to come
        //    down before the indexes they back, and go back up afterwards.
        // 2. TEXT columns cannot be indexed, so the varchar() shrinks must
        //    happen BEFORE the unique indexes are created.
        // 3. Every statement is guarded on information_schema, because a
        //    previous failed attempt may have left the database half-migrated
        //    (and MySQL DDL auto-commits, so EF's transaction cannot roll it
        //    back). Guarded statements make the migration re-runnable from
        //    any of those states.

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---- 0. De-duplicate before the unique indexes --------------------
            // The old check-then-insert code could create duplicate profile
            // rows, services, locations and areas. Keep the earliest row;
            // Customers/Technicians duplicates that already own jobs/reviews
            // are left alone (the unique index below then fails loudly rather
            // than silently picking a winner).
            migrationBuilder.Sql(@"
                DELETE c1 FROM Customers c1
                INNER JOIN Customers c2 ON c1.UserId = c2.UserId AND c1.Id > c2.Id
                WHERE NOT EXISTS (SELECT 1 FROM JobRequests j WHERE j.CustomerId = c1.Id)
                  AND NOT EXISTS (SELECT 1 FROM Reviews r WHERE r.CustomerId = c1.Id);");

            migrationBuilder.Sql(@"
                DELETE t1 FROM Technicians t1
                INNER JOIN Technicians t2 ON t1.UserId = t2.UserId AND t1.Id > t2.Id
                WHERE NOT EXISTS (SELECT 1 FROM JobRequests j WHERE j.TechnicianId = t1.Id)
                  AND NOT EXISTS (SELECT 1 FROM Reviews r WHERE r.TechnicianId = t1.Id);");

            migrationBuilder.Sql(@"
                DELETE s1 FROM Services s1
                INNER JOIN Services s2 ON LOWER(s1.Name) = LOWER(s2.Name) AND s1.Id > s2.Id
                WHERE NOT EXISTS (SELECT 1 FROM JobRequests j WHERE j.ServiceId = s1.Id);");

            migrationBuilder.Sql(@"
                DELETE l1 FROM Locations l1
                INNER JOIN Locations l2 ON LOWER(l1.Name) = LOWER(l2.Name) AND l1.Id > l2.Id
                WHERE NOT EXISTS (SELECT 1 FROM LocationAreas a WHERE a.LocationId = l1.Id);");

            migrationBuilder.Sql(@"
                DELETE a1 FROM LocationAreas a1
                INNER JOIN LocationAreas a2
                    ON a1.LocationId = a2.LocationId AND LOWER(a1.Name) = LOWER(a2.Name) AND a1.Id > a2.Id;");

            // ---- 1. Drop FKs backing the indexes we are about to replace -------
            DropForeignKeyIfExists(migrationBuilder, "Technicians", "FK_Technicians_AspNetUsers_UserId");
            DropForeignKeyIfExists(migrationBuilder, "Customers", "FK_Customers_AspNetUsers_UserId");
            DropForeignKeyIfExists(migrationBuilder, "Reviews", "FK_Reviews_Technicians_TechnicianId");
            DropForeignKeyIfExists(migrationBuilder, "Reviews", "FK_Reviews_Customers_CustomerId");
            DropForeignKeyIfExists(migrationBuilder, "Reviews", "FK_Reviews_JobRequests_JobRequestId");
            DropForeignKeyIfExists(migrationBuilder, "JobRequests", "FK_JobRequests_Customers_CustomerId");
            DropForeignKeyIfExists(migrationBuilder, "JobRequests", "FK_JobRequests_Technicians_TechnicianId");
            DropForeignKeyIfExists(migrationBuilder, "LocationAreas", "FK_LocationAreas_Locations_LocationId");

            // ---- 2. Drop the old single-column indexes -------------------------
            DropIndexIfExists(migrationBuilder, "Technicians", "IX_Technicians_UserId");
            DropIndexIfExists(migrationBuilder, "Customers", "IX_Customers_UserId");
            DropIndexIfExists(migrationBuilder, "Reviews", "IX_Reviews_TechnicianId");
            DropIndexIfExists(migrationBuilder, "Reviews", "IX_Reviews_CustomerId");
            DropIndexIfExists(migrationBuilder, "JobRequests", "IX_JobRequests_CustomerId");
            DropIndexIfExists(migrationBuilder, "JobRequests", "IX_JobRequests_TechnicianId");
            DropIndexIfExists(migrationBuilder, "LocationAreas", "IX_LocationAreas_LocationId");

            // ---- 3. Columns: drop dead ones, add RowVersion, shrink lengths ----
            // (Shrinks BEFORE index creation: longtext cannot be indexed.)
            DropColumnIfExists(migrationBuilder, "Services", "Description");
            DropColumnIfExists(migrationBuilder, "Services", "ImageUrl");
            DropColumnIfExists(migrationBuilder, "JobRequests", "ProfileImageUrl");
            AddColumnIfMissing(migrationBuilder, "JobRequests", "RowVersion", "longblob NULL");
            migrationBuilder.Sql("UPDATE `JobRequests` SET `RowVersion` = '' WHERE `RowVersion` IS NULL;");
            migrationBuilder.Sql("ALTER TABLE `JobRequests` MODIFY COLUMN `RowVersion` longblob NOT NULL;");

            ShrinkColumn(migrationBuilder, "Technicians", "Location", "varchar(255) CHARACTER SET utf8mb4");
            ShrinkColumn(migrationBuilder, "Services", "Name", "varchar(120) CHARACTER SET utf8mb4");
            ShrinkColumn(migrationBuilder, "Services", "Category", "varchar(80) CHARACTER SET utf8mb4");
            ShrinkColumn(migrationBuilder, "Locations", "Name", "varchar(120) CHARACTER SET utf8mb4");
            ShrinkColumn(migrationBuilder, "LocationAreas", "Name", "varchar(160) CHARACTER SET utf8mb4");
            ShrinkColumn(migrationBuilder, "JobRequests", "Location", "varchar(255) CHARACTER SET utf8mb4");
            ShrinkColumn(migrationBuilder, "JobRequests", "DeclineReason", "varchar(400) CHARACTER SET utf8mb4", nullable: true);
            ShrinkColumn(migrationBuilder, "JobRequests", "CancellationNote", "varchar(400) CHARACTER SET utf8mb4", nullable: true);
            ShrinkColumn(migrationBuilder, "Customers", "Location", "varchar(255) CHARACTER SET utf8mb4");

            // ---- 4. New indexes (unique where the model requires it) -----------
            CreateIndexIfMissing(migrationBuilder, "Technicians", "IX_Technicians_UserId", "CREATE UNIQUE INDEX `IX_Technicians_UserId` ON `Technicians` (`UserId`)");
            CreateIndexIfMissing(migrationBuilder, "Customers", "IX_Customers_UserId", "CREATE UNIQUE INDEX `IX_Customers_UserId` ON `Customers` (`UserId`)");
            CreateIndexIfMissing(migrationBuilder, "Reviews", "IX_Reviews_TechnicianId_DateCreated", "CREATE INDEX `IX_Reviews_TechnicianId_DateCreated` ON `Reviews` (`TechnicianId`, `DateCreated`)");
            CreateIndexIfMissing(migrationBuilder, "Reviews", "IX_Reviews_CustomerId", "CREATE INDEX `IX_Reviews_CustomerId` ON `Reviews` (`CustomerId`)");
            CreateIndexIfMissing(migrationBuilder, "JobRequests", "IX_JobRequests_CustomerId_Status_DateCreated", "CREATE INDEX `IX_JobRequests_CustomerId_Status_DateCreated` ON `JobRequests` (`CustomerId`, `Status`, `DateCreated`)");
            CreateIndexIfMissing(migrationBuilder, "JobRequests", "IX_JobRequests_TechnicianId_Status_DateCreated", "CREATE INDEX `IX_JobRequests_TechnicianId_Status_DateCreated` ON `JobRequests` (`TechnicianId`, `Status`, `DateCreated`)");
            CreateIndexIfMissing(migrationBuilder, "LocationAreas", "IX_LocationAreas_LocationId_Name", "CREATE UNIQUE INDEX `IX_LocationAreas_LocationId_Name` ON `LocationAreas` (`LocationId`, `Name`)");
            // IX_LocationAreas_LocationId is auto-created by MySQL for the FK below.
            CreateIndexIfMissing(migrationBuilder, "Services", "IX_Services_Name", "CREATE UNIQUE INDEX `IX_Services_Name` ON `Services` (`Name`)");
            CreateIndexIfMissing(migrationBuilder, "Locations", "IX_Locations_Name", "CREATE UNIQUE INDEX `IX_Locations_Name` ON `Locations` (`Name`)");
            CreateIndexIfMissing(migrationBuilder, "Technicians", "IX_Technicians_IsAvailable_IsProfileComplete", "CREATE INDEX `IX_Technicians_IsAvailable_IsProfileComplete` ON `Technicians` (`IsAvailable`, `IsProfileComplete`)");

            // ---- 5. Recreate the FKs (all Cascade, as before) -------------------
            AddForeignKeyIfMissing(migrationBuilder, "Technicians", "FK_Technicians_AspNetUsers_UserId",
                "ALTER TABLE `Technicians` ADD CONSTRAINT `FK_Technicians_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "Customers", "FK_Customers_AspNetUsers_UserId",
                "ALTER TABLE `Customers` ADD CONSTRAINT `FK_Customers_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "Reviews", "FK_Reviews_Technicians_TechnicianId",
                "ALTER TABLE `Reviews` ADD CONSTRAINT `FK_Reviews_Technicians_TechnicianId` FOREIGN KEY (`TechnicianId`) REFERENCES `Technicians` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "Reviews", "FK_Reviews_Customers_CustomerId",
                "ALTER TABLE `Reviews` ADD CONSTRAINT `FK_Reviews_Customers_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `Customers` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "Reviews", "FK_Reviews_JobRequests_JobRequestId",
                "ALTER TABLE `Reviews` ADD CONSTRAINT `FK_Reviews_JobRequests_JobRequestId` FOREIGN KEY (`JobRequestId`) REFERENCES `JobRequests` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "JobRequests", "FK_JobRequests_Customers_CustomerId",
                "ALTER TABLE `JobRequests` ADD CONSTRAINT `FK_JobRequests_Customers_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `Customers` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "JobRequests", "FK_JobRequests_Technicians_TechnicianId",
                "ALTER TABLE `JobRequests` ADD CONSTRAINT `FK_JobRequests_Technicians_TechnicianId` FOREIGN KEY (`TechnicianId`) REFERENCES `Technicians` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "LocationAreas", "FK_LocationAreas_Locations_LocationId",
                "ALTER TABLE `LocationAreas` ADD CONSTRAINT `FK_LocationAreas_Locations_LocationId` FOREIGN KEY (`LocationId`) REFERENCES `Locations` (`Id`) ON DELETE CASCADE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            DropForeignKeyIfExists(migrationBuilder, "Technicians", "FK_Technicians_AspNetUsers_UserId");
            DropForeignKeyIfExists(migrationBuilder, "Customers", "FK_Customers_AspNetUsers_UserId");
            DropForeignKeyIfExists(migrationBuilder, "Reviews", "FK_Reviews_Technicians_TechnicianId");
            DropForeignKeyIfExists(migrationBuilder, "Reviews", "FK_Reviews_Customers_CustomerId");
            DropForeignKeyIfExists(migrationBuilder, "Reviews", "FK_Reviews_JobRequests_JobRequestId");
            DropForeignKeyIfExists(migrationBuilder, "JobRequests", "FK_JobRequests_Customers_CustomerId");
            DropForeignKeyIfExists(migrationBuilder, "JobRequests", "FK_JobRequests_Technicians_TechnicianId");
            DropForeignKeyIfExists(migrationBuilder, "LocationAreas", "FK_LocationAreas_Locations_LocationId");

            DropIndexIfExists(migrationBuilder, "Technicians", "IX_Technicians_UserId");
            DropIndexIfExists(migrationBuilder, "Technicians", "IX_Technicians_IsAvailable_IsProfileComplete");
            DropIndexIfExists(migrationBuilder, "Customers", "IX_Customers_UserId");
            DropIndexIfExists(migrationBuilder, "Reviews", "IX_Reviews_TechnicianId_DateCreated");
            DropIndexIfExists(migrationBuilder, "Reviews", "IX_Reviews_CustomerId");
            DropIndexIfExists(migrationBuilder, "LocationAreas", "IX_LocationAreas_LocationId_Name");
            DropIndexIfExists(migrationBuilder, "LocationAreas", "IX_LocationAreas_LocationId");
            DropIndexIfExists(migrationBuilder, "Services", "IX_Services_Name");
            DropIndexIfExists(migrationBuilder, "Locations", "IX_Locations_Name");
            DropIndexIfExists(migrationBuilder, "JobRequests", "IX_JobRequests_CustomerId_Status_DateCreated");
            DropIndexIfExists(migrationBuilder, "JobRequests", "IX_JobRequests_TechnicianId_Status_DateCreated");

            CreateIndexIfMissing(migrationBuilder, "Technicians", "IX_Technicians_UserId", "CREATE INDEX `IX_Technicians_UserId` ON `Technicians` (`UserId`)");
            CreateIndexIfMissing(migrationBuilder, "Customers", "IX_Customers_UserId", "CREATE INDEX `IX_Customers_UserId` ON `Customers` (`UserId`)");
            CreateIndexIfMissing(migrationBuilder, "Reviews", "IX_Reviews_TechnicianId", "CREATE INDEX `IX_Reviews_TechnicianId` ON `Reviews` (`TechnicianId`)");
            CreateIndexIfMissing(migrationBuilder, "JobRequests", "IX_JobRequests_CustomerId", "CREATE INDEX `IX_JobRequests_CustomerId` ON `JobRequests` (`CustomerId`)");
            CreateIndexIfMissing(migrationBuilder, "JobRequests", "IX_JobRequests_TechnicianId", "CREATE INDEX `IX_JobRequests_TechnicianId` ON `JobRequests` (`TechnicianId`)");

            AddForeignKeyIfMissing(migrationBuilder, "Technicians", "FK_Technicians_AspNetUsers_UserId",
                "ALTER TABLE `Technicians` ADD CONSTRAINT `FK_Technicians_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "Customers", "FK_Customers_AspNetUsers_UserId",
                "ALTER TABLE `Customers` ADD CONSTRAINT `FK_Customers_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "Reviews", "FK_Reviews_Technicians_TechnicianId",
                "ALTER TABLE `Reviews` ADD CONSTRAINT `FK_Reviews_Technicians_TechnicianId` FOREIGN KEY (`TechnicianId`) REFERENCES `Technicians` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "Reviews", "FK_Reviews_Customers_CustomerId",
                "ALTER TABLE `Reviews` ADD CONSTRAINT `FK_Reviews_Customers_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `Customers` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "Reviews", "FK_Reviews_JobRequests_JobRequestId",
                "ALTER TABLE `Reviews` ADD CONSTRAINT `FK_Reviews_JobRequests_JobRequestId` FOREIGN KEY (`JobRequestId`) REFERENCES `JobRequests` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "JobRequests", "FK_JobRequests_Customers_CustomerId",
                "ALTER TABLE `JobRequests` ADD CONSTRAINT `FK_JobRequests_Customers_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `Customers` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "JobRequests", "FK_JobRequests_Technicians_TechnicianId",
                "ALTER TABLE `JobRequests` ADD CONSTRAINT `FK_JobRequests_Technicians_TechnicianId` FOREIGN KEY (`TechnicianId`) REFERENCES `Technicians` (`Id`) ON DELETE CASCADE");
            AddForeignKeyIfMissing(migrationBuilder, "LocationAreas", "FK_LocationAreas_Locations_LocationId",
                "ALTER TABLE `LocationAreas` ADD CONSTRAINT `FK_LocationAreas_Locations_LocationId` FOREIGN KEY (`LocationId`) REFERENCES `Locations` (`Id`) ON DELETE CASCADE");

            DropColumnIfExists(migrationBuilder, "JobRequests", "RowVersion");
            AddColumnIfMissing(migrationBuilder, "Services", "Description", "longtext NOT NULL");
            AddColumnIfMissing(migrationBuilder, "Services", "ImageUrl", "longtext NOT NULL");
            AddColumnIfMissing(migrationBuilder, "JobRequests", "ProfileImageUrl", "longtext NULL");

            ShrinkColumn(migrationBuilder, "Technicians", "Location", "longtext", reverse: true);
            ShrinkColumn(migrationBuilder, "Services", "Name", "longtext", reverse: true);
            ShrinkColumn(migrationBuilder, "Services", "Category", "longtext", reverse: true);
            ShrinkColumn(migrationBuilder, "Locations", "Name", "longtext", reverse: true);
            ShrinkColumn(migrationBuilder, "LocationAreas", "Name", "longtext", reverse: true);
            ShrinkColumn(migrationBuilder, "JobRequests", "Location", "longtext", reverse: true);
            ShrinkColumn(migrationBuilder, "JobRequests", "DeclineReason", "longtext", nullable: true, reverse: true);
            ShrinkColumn(migrationBuilder, "JobRequests", "CancellationNote", "longtext", nullable: true, reverse: true);
            ShrinkColumn(migrationBuilder, "Customers", "Location", "longtext", reverse: true);
        }

        // ---- Existence-guarded helpers -----------------------------------------
        // MySQL 8 has no IF EXISTS for these DDL forms, so each statement is
        // wrapped in a prepared statement that only runs when the guard passes.

        private static void DropForeignKeyIfExists(MigrationBuilder migrationBuilder, string table, string constraint)
        {
            migrationBuilder.Sql($@"
                SET @ddl = IF((SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS
                    WHERE CONSTRAINT_SCHEMA = DATABASE() AND TABLE_NAME = '{table}' AND CONSTRAINT_NAME = '{constraint}' AND CONSTRAINT_TYPE = 'FOREIGN KEY') > 0,
                    'ALTER TABLE `{table}` DROP FOREIGN KEY `{constraint}`', 'SELECT 1');
                PREPARE stmt FROM @ddl; EXECUTE stmt; DEALLOCATE PREPARE stmt;");
        }

        private static void AddForeignKeyIfMissing(MigrationBuilder migrationBuilder, string table, string constraint, string sql)
        {
            migrationBuilder.Sql($@"
                SET @ddl = IF((SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS
                    WHERE CONSTRAINT_SCHEMA = DATABASE() AND TABLE_NAME = '{table}' AND CONSTRAINT_NAME = '{constraint}' AND CONSTRAINT_TYPE = 'FOREIGN KEY') = 0,
                    '{Escape(sql)}', 'SELECT 1');
                PREPARE stmt FROM @ddl; EXECUTE stmt; DEALLOCATE PREPARE stmt;");
        }

        private static void DropIndexIfExists(MigrationBuilder migrationBuilder, string table, string index)
        {
            migrationBuilder.Sql($@"
                SET @ddl = IF((SELECT COUNT(*) FROM information_schema.STATISTICS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{table}' AND INDEX_NAME = '{index}') > 0,
                    'ALTER TABLE `{table}` DROP INDEX `{index}`', 'SELECT 1');
                PREPARE stmt FROM @ddl; EXECUTE stmt; DEALLOCATE PREPARE stmt;");
        }

        private static void CreateIndexIfMissing(MigrationBuilder migrationBuilder, string table, string index, string sql)
        {
            migrationBuilder.Sql($@"
                SET @ddl = IF((SELECT COUNT(*) FROM information_schema.STATISTICS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{table}' AND INDEX_NAME = '{index}') = 0,
                    '{Escape(sql)}', 'SELECT 1');
                PREPARE stmt FROM @ddl; EXECUTE stmt; DEALLOCATE PREPARE stmt;");
        }

        private static void DropColumnIfExists(MigrationBuilder migrationBuilder, string table, string column)
        {
            migrationBuilder.Sql($@"
                SET @ddl = IF((SELECT COUNT(*) FROM information_schema.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{table}' AND COLUMN_NAME = '{column}') > 0,
                    'ALTER TABLE `{table}` DROP COLUMN `{column}`', 'SELECT 1');
                PREPARE stmt FROM @ddl; EXECUTE stmt; DEALLOCATE PREPARE stmt;");
        }

        private static void AddColumnIfMissing(MigrationBuilder migrationBuilder, string table, string column, string definition)
        {
            migrationBuilder.Sql($@"
                SET @ddl = IF((SELECT COUNT(*) FROM information_schema.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{table}' AND COLUMN_NAME = '{column}') = 0,
                    'ALTER TABLE `{table}` ADD COLUMN `{column}` {definition}', 'SELECT 1');
                PREPARE stmt FROM @ddl; EXECUTE stmt; DEALLOCATE PREPARE stmt;");
        }

        private static void ShrinkColumn(MigrationBuilder migrationBuilder, string table, string column, string newType,
            bool nullable = false, bool reverse = false)
        {
            // Only alter when the current type is not already the target type.
            // Callers pass the full column definition (e.g. "varchar(120)
            // CHARACTER SET utf8mb4"); nullability is appended here. The
            // guard compares COLUMN_TYPE, which is just the type+length
            // part (e.g. "varchar(120)"), without charset/collation.
            var nullability = nullable ? "NULL" : "NOT NULL";
            var typeOnly = newType.Split(' ')[0].ToLowerInvariant();
            var condition = reverse
                ? $"COLUMN_TYPE NOT LIKE '%text%' AND COLUMN_TYPE LIKE 'varchar%'"
                : $"COLUMN_TYPE <> '{typeOnly}'";
            if (reverse && newType.Contains("text"))
            {
                // Going back to longtext: guard is "is currently varchar".
                condition = "COLUMN_TYPE LIKE 'varchar%'";
            }
            migrationBuilder.Sql($@"
                SET @ddl = IF((SELECT COUNT(*) FROM information_schema.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{table}' AND COLUMN_NAME = '{column}' AND {condition}) > 0,
                    'ALTER TABLE `{table}` MODIFY COLUMN `{column}` {newType} {nullability}', 'SELECT 1');
                PREPARE stmt FROM @ddl; EXECUTE stmt; DEALLOCATE PREPARE stmt;");
        }

        private static string Escape(string sql) => sql.Replace("'", "''").Replace("\\", "\\\\");
    }
}
