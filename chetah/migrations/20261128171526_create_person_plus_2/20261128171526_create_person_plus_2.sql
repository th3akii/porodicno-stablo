CREATE TABLE "person" (
    "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
    "first_name" TEXT NOT NULL,
    "last_name" TEXT NOT NULL,
    "gender" TEXT NOT NULL,
    "mother_id" INTEGER,
    "father_id" INTEGER,
    CONSTRAINT "fk_person_mother" FOREIGN KEY ("mother_id") REFERENCES "person" ("id"),
    CONSTRAINT "fk_person_father" FOREIGN KEY ("father_id") REFERENCES "person" ("id")
)

--> statement-breakpoint

-- "person": add foreign key "fk_person_mother" ("mother_id") (part of the table's own CREATE/DROP)

--> statement-breakpoint

-- "person": add foreign key "fk_person_father" ("father_id") (part of the table's own CREATE/DROP)
