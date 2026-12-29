CREATE TABLE IF NOT EXISTS pictures(pattern INTEGER PRIMARY KEY, png BLOB NOT NULL, sha TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS saves(id INTEGER PRIMARY KEY,slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 20),sha TEXT NOT NULL,stamp INTEGER NOT NULL,bytes BLOB NOT NULL,detail TEXT DEFAULT '',fields TEXT DEFAULT '',pattern INTEGER,source TEXT DEFAULT '',label TEXT DEFAULT '',star INTEGER DEFAULT 0, UNIQUE(slot,sha));
CREATE INDEX IF NOT EXISTS chronology ON saves(stamp DESC);

CREATE TABLE IF NOT EXISTS annotations(save_id INTEGER PRIMARY KEY REFERENCES saves(id), tags TEXT NOT NULL, notes TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS origin_names(guid TEXT PRIMARY KEY, name TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS campaign_names(guid TEXT PRIMARY KEY, name TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS save_campaign(save_id INTEGER PRIMARY KEY REFERENCES saves(id), guid TEXT NOT NULL, history TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS native_labels(kind TEXT NOT NULL, code INTEGER NOT NULL, label TEXT NOT NULL, PRIMARY KEY(kind,code));
CREATE TABLE IF NOT EXISTS loaded_facts(save_id INTEGER PRIMARY KEY REFERENCES saves(id) ON DELETE CASCADE, chapter INTEGER NOT NULL, save_count INTEGER NOT NULL, difficulty INTEGER NOT NULL);
CREATE INDEX IF NOT EXISTS by_campaign ON save_campaign(guid);
CREATE TABLE IF NOT EXISTS recycled(save_id INTEGER PRIMARY KEY REFERENCES saves(id),deleted_at INTEGER NOT NULL);
CREATE TABLE IF NOT EXISTS thumbnail_conflicts(chapter INTEGER,progress INTEGER,complete INTEGER,expected INTEGER,observed INTEGER,PRIMARY KEY(chapter,progress,complete,expected,observed));
CREATE INDEX IF NOT EXISTS slot_time ON saves(slot,stamp);
CREATE INDEX IF NOT EXISTS cards ON saves(stamp DESC,id DESC,slot,sha,detail,fields,pattern,source,label,star);
