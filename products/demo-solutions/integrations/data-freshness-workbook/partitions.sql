CREATE TABLE partitions (
  dataset TEXT NOT NULL,
  partition_id TEXT NOT NULL,
  completed_at TEXT NOT NULL,
  row_count INTEGER NOT NULL CHECK (row_count >= 0),
  PRIMARY KEY (dataset, partition_id)
);
