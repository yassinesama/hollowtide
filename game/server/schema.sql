-- The players' games and the shared leaderboard (game/server/worker.js). make server-db puts this in the database.
CREATE TABLE IF NOT EXISTS games (
  device TEXT NOT NULL,          -- the hidden random id the game made once on the player's computer
  game TEXT NOT NULL,            -- a random id per game started
  build TEXT,                    -- the build stamp the game was played on
  map TEXT,                      -- from the log's first line
  lines INTEGER NOT NULL,        -- lines in the log: the longest copy wins
  name TEXT,                     -- the nickname typed for the leaderboard, when there is one
  why TEXT,                      -- what sent the last copy: night, end, menu, minute, close
  first_at TEXT, at TEXT,        -- first and last copy received (UTC)
  body TEXT NOT NULL,            -- the whole command log, the same text as the save
  PRIMARY KEY (device, game)
);
CREATE TABLE IF NOT EXISTS runs (
  runId TEXT PRIMARY KEY, device TEXT NOT NULL, map TEXT NOT NULL, name TEXT, date TEXT, build TEXT,
  nights INTEGER, seconds REAL, fireHp INTEGER, cause TEXT, killed INTEGER, built INTEGER, minutes REAL
);
CREATE INDEX IF NOT EXISTS runs_board ON runs (map, nights DESC, seconds DESC, fireHp DESC, date);
