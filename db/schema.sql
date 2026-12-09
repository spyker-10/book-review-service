-- Executed by the MariaDB container the first time it initialises its data directory.

CREATE TABLE IF NOT EXISTS reviews (
    id             CHAR(36) CHARACTER SET ascii NOT NULL,
    book_id        VARCHAR(64)   NOT NULL,
    review_text    TEXT          NOT NULL,
    score          INT           NOT NULL,
    status         VARCHAR(16)   NOT NULL,

    -- Filled asynchronously once the review has been enriched from the book catalog.
    book_title     TEXT          NULL,
    book_authors   JSON          NULL,
    book_languages JSON          NULL,
    book_subjects  JSON          NULL,
    book_cover_url VARCHAR(2048) NULL,

    created_at     DATETIME(6)   NOT NULL,
    updated_at     DATETIME(6)   NOT NULL,

    PRIMARY KEY (id),
    INDEX ix_reviews_book_id (book_id),
    CONSTRAINT ck_reviews_score CHECK (score BETWEEN 1 AND 10),
    CONSTRAINT ck_reviews_status CHECK (status IN ('Pending', 'Completed', 'Failed'))
) DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
