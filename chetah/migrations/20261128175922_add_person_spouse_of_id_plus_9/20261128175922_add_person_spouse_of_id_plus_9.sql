-- ALTER TABLE "person" ADD COLUMN "spouse_of_id" INTEGER (done by the rebuild of "person")

--> statement-breakpoint

-- rebuild "person": add foreign key "fk_person_spouse_of" ("spouse_of_id")

--> statement-breakpoint

PRAGMA legacy_alter_table = ON

--> statement-breakpoint

CREATE TABLE "__chetah_new_person" (
    "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    "first_name" TEXT NOT NULL,
    "last_name" TEXT NOT NULL,
    "gender" TEXT NOT NULL,
    "mother_id" INTEGER,
    "father_id" INTEGER,
    "spouse_of_id" INTEGER,
    CONSTRAINT "fk_person_mother" FOREIGN KEY ("mother_id") REFERENCES "person" ("id"),
    CONSTRAINT "fk_person_father" FOREIGN KEY ("father_id") REFERENCES "person" ("id"),
    CONSTRAINT "fk_person_spouse_of" FOREIGN KEY ("spouse_of_id") REFERENCES "person" ("id")
)

--> statement-breakpoint

INSERT INTO "__chetah_new_person" ("id", "first_name", "last_name", "gender", "mother_id", "father_id") SELECT "id", "first_name", "last_name", "gender", "mother_id", "father_id" FROM "person"

--> statement-breakpoint

DELETE FROM sqlite_sequence WHERE name = '__chetah_new_person'

--> statement-breakpoint

INSERT INTO sqlite_sequence (name, seq) SELECT '__chetah_new_person', seq FROM sqlite_sequence WHERE name = 'person'

--> statement-breakpoint

DROP TABLE "person"

--> statement-breakpoint

ALTER TABLE "__chetah_new_person" RENAME TO "person"

--> statement-breakpoint

PRAGMA legacy_alter_table = OFF
