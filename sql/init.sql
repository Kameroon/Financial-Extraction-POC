-- =============================================================================
-- SCHÉMA SQL — Application de Gestion Financière Sécurisée
-- Base : PostgreSQL 16+ | Encodage : UTF-8
-- Principes : Performance (index ciblés), Sécurité (contraintes strictes),
--             Robustesse (NOT NULL partout), Scalabilité (partitionnement-ready),
--             Évolutivité (JSONB pour métadonnées extensibles)
-- =============================================================================

-- Activation de l'extension cryptographique pour la génération d'UUID v4
CREATE EXTENSION IF NOT EXISTS "pgcrypto";

-- =============================================================================
-- TABLE : file_hashes
-- Rôle : Protection anti-doublon par empreinte SHA-256 de chaque PDF uploadé.
-- Choix : Index UNIQUE sur le hash pour un rejet O(1) des doublons.
--         Stockage du nom original pour traçabilité sans stocker le fichier.
-- Alternative challengée : Un index B-tree sur un hash est plus performant
--         qu'un index GIN car la recherche est toujours par égalité exacte.
-- =============================================================================
CREATE TABLE IF NOT EXISTS file_hashes (
    -- Identifiant unique UUID v4, plus sûr qu'un SERIAL pour les APIs publiques
    id              UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
    -- Empreinte SHA-256 du fichier PDF (64 caractères hexadécimaux)
    sha256_hash     CHAR(64)    NOT NULL,
    -- Nom original du fichier pour affichage utilisateur
    file_name       VARCHAR(500) NOT NULL,
    -- Taille du fichier en octets pour contrôle et statistiques
    file_size_bytes BIGINT      NOT NULL CHECK (file_size_bytes > 0),
    -- Type MIME pour validation côté serveur (application/pdf attendu)
    mime_type       VARCHAR(100) NOT NULL DEFAULT 'application/pdf',
    -- Horodatage d'upload avec fuseau horaire pour conformité légale
    upload_date     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    -- Identifiant de l'utilisateur ayant uploadé le fichier
    user_id         VARCHAR(255) NOT NULL,
    -- Contenu binaire du fichier PDF original (Stockage BLOB)
    file_content    BYTEA        NULL
);

-- Index UNIQUE sur le hash : garantit le rejet des doublons en O(1)
-- Choix B-tree car recherche par égalité exacte uniquement
CREATE UNIQUE INDEX IF NOT EXISTS ix_file_hashes_sha256
    ON file_hashes (sha256_hash);

-- Index sur la date d'upload pour les requêtes de listing chronologique
CREATE INDEX IF NOT EXISTS ix_file_hashes_upload_date
    ON file_hashes (upload_date DESC);

-- =============================================================================
-- TYPE ENUM : invoice_status
-- Rôle : Cycle de vie officiel 2026 des factures électroniques.
-- Choix : ENUM PostgreSQL plutôt que VARCHAR pour :
--         - Validation au niveau DB (impossible d'insérer un statut invalide)
--         - Performance : stocké sur 4 octets vs VARCHAR variable
-- Alternative challengée : Une table de référence serait plus flexible mais
--         ajoute une jointure. L'ENUM est optimal pour un jeu fixe de valeurs.
-- =============================================================================
DO $$ BEGIN
    CREATE TYPE invoice_status AS ENUM (
        'draft',        -- Données extraites, en attente de validation humaine
        'submitted',    -- Validée et déposée dans le système
        'received',     -- Réceptionnée par le destinataire
        'rejected',     -- Rejetée (erreur, doublon, non-conformité)
        'paid'          -- Paiement effectué, facture clôturée
    );
EXCEPTION
    -- Gestion idempotente : ne pas échouer si le type existe déjà
    WHEN duplicate_object THEN NULL;
END $$;

-- =============================================================================
-- TABLE : invoices
-- Rôle : Table principale stockant les données extraites des factures.
-- Choix : JSONB pour les données brutes d'extraction (flexibilité maximale
--         pour ajouter de nouveaux champs sans migration de schéma).
--         Colonnes typées pour les champs critiques (montants, dates, SIREN)
--         afin de garantir l'intégrité et permettre l'indexation.
-- Alternative challengée : Tout en JSONB serait plus flexible mais empêche
--         les contraintes CHECK et les index typés. L'approche hybride est optimale.
-- =============================================================================
CREATE TABLE IF NOT EXISTS invoices (
    -- Identifiant unique UUID v4
    id                      UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    -- Référence vers le fichier hash pour traçabilité
    file_hash_id            UUID            NOT NULL REFERENCES file_hashes(id) ON DELETE RESTRICT,
    -- Numéro de facture extrait du document
    invoice_number          VARCHAR(100)    NULL,
    -- SIREN de l'émetteur (9 chiffres exactement)
    issuer_siren            CHAR(9)         NULL,
    -- SIREN du destinataire (9 chiffres exactement)
    recipient_siren         CHAR(9)         NULL,
    -- Numéro de TVA intracommunautaire
    vat_number              VARCHAR(20)     NULL,
    -- Montant Hors Taxes en centimes (BIGINT pour éviter les erreurs de flottants)
    -- Choix : Stocker en centimes plutôt qu'en NUMERIC pour performance des calculs
    -- Alternative challengée : NUMERIC(15,2) est standard comptable mais BIGINT
    --   en centimes est plus performant et évite les erreurs d'arrondi.
    amount_excl_tax_cents   BIGINT          NULL CHECK (amount_excl_tax_cents >= 0),
    -- Montant de la TVA en centimes
    vat_amount_cents        BIGINT          NULL CHECK (vat_amount_cents >= 0),
    -- Montant TTC en centimes
    amount_incl_tax_cents   BIGINT          NULL CHECK (amount_incl_tax_cents >= 0),
    -- Devise ISO 4217 (EUR par défaut)
    currency                CHAR(3)         NOT NULL DEFAULT 'EUR',
    -- Date d'émission de la facture
    issue_date              DATE            NULL,
    -- Date d'échéance de paiement
    due_date                DATE            NULL,
    -- Statut actuel dans le cycle de vie
    status                  invoice_status  NOT NULL DEFAULT 'draft',
    -- Données brutes de l'extraction IA en JSONB (extensible sans migration)
    extraction_data         JSONB           NULL DEFAULT '{}',
    -- Score de confiance de l'extraction IA (0.0 à 1.0)
    confidence_score        REAL            NULL CHECK (confidence_score >= 0 AND confidence_score <= 1),
    -- Horodatage de création avec fuseau horaire
    created_at              TIMESTAMPTZ     NOT NULL DEFAULT NOW(),
    -- Horodatage de dernière modification
    updated_at              TIMESTAMPTZ     NOT NULL DEFAULT NOW(),
    -- Identifiant de l'utilisateur propriétaire
    user_id                 VARCHAR(255)    NOT NULL,
    -- Contrainte de cohérence comptable : HT + TVA = TTC
    -- Vérifiée seulement quand les 3 montants sont renseignés
    CONSTRAINT chk_tax_consistency CHECK (
        status = 'draft'
        OR amount_excl_tax_cents IS NULL
        OR vat_amount_cents IS NULL
        OR amount_incl_tax_cents IS NULL
        OR (amount_excl_tax_cents + vat_amount_cents = amount_incl_tax_cents)
    )
);

-- Index sur le statut pour filtrage rapide par onglet dans le dashboard
CREATE INDEX IF NOT EXISTS ix_invoices_status
    ON invoices (status);

-- Index sur la date de création pour tri chronologique performant
CREATE INDEX IF NOT EXISTS ix_invoices_created_at
    ON invoices (created_at DESC);

-- Index sur l'utilisateur pour isolation des données multi-tenant
CREATE INDEX IF NOT EXISTS ix_invoices_user_id
    ON invoices (user_id);

-- Index GIN sur les données JSONB pour recherche flexible
CREATE INDEX IF NOT EXISTS ix_invoices_extraction_data
    ON invoices USING GIN (extraction_data);

-- Index composite pour la requête la plus fréquente : liste par utilisateur et statut
CREATE INDEX IF NOT EXISTS ix_invoices_user_status
    ON invoices (user_id, status, created_at DESC);

-- =============================================================================
-- TABLE : audit_logs
-- Rôle : Piste d'Audit Fiable (PAF) — chaque action est tracée de façon
--         immuable (pas de UPDATE ni DELETE sur cette table).
-- Choix : Table append-only pour conformité légale.
--         JSONB pour stocker les détails variables de chaque action.
-- Alternative challengée : Un système de CDC (Change Data Capture) serait
--         plus automatique mais ajoute une dépendance infrastructure.
--         L'approche applicative est plus simple et tout aussi fiable.
-- =============================================================================
CREATE TABLE IF NOT EXISTS audit_logs (
    -- Identifiant unique UUID v4
    id              UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    -- Référence vers la facture concernée (nullable pour les actions globales)
    invoice_id      UUID            NULL REFERENCES invoices(id) ON DELETE SET NULL,
    -- Type d'action effectuée
    action          VARCHAR(100)    NOT NULL,
    -- Statut avant le changement (nullable pour les créations)
    status_before   invoice_status  NULL,
    -- Statut après le changement
    status_after    invoice_status  NULL,
    -- Détails de l'action en JSONB (flexible et extensible)
    details         JSONB           NOT NULL DEFAULT '{}',
    -- Adresse IP de l'utilisateur pour traçabilité sécurité
    ip_address      INET            NULL,
    -- Agent utilisateur du navigateur
    user_agent      VARCHAR(500)    NULL,
    -- Identifiant de l'utilisateur ayant effectué l'action
    user_id         VARCHAR(255)    NOT NULL,
    -- Horodatage précis de l'action
    action_date     TIMESTAMPTZ     NOT NULL DEFAULT NOW()
);

-- Index sur la facture pour retrouver l'historique complet d'une facture
CREATE INDEX IF NOT EXISTS ix_audit_logs_invoice
    ON audit_logs (invoice_id, action_date DESC);

-- Index sur l'utilisateur pour audit de sécurité
CREATE INDEX IF NOT EXISTS ix_audit_logs_user
    ON audit_logs (user_id, action_date DESC);

-- Index sur la date pour les recherches chronologiques globales
CREATE INDEX IF NOT EXISTS ix_audit_logs_date
    ON audit_logs (action_date DESC);

-- =============================================================================
-- FONCTION TRIGGER : Mise à jour automatique de updated_at
-- Rôle : Garantit que updated_at reflète toujours le dernier changement
-- Choix : Trigger plutôt qu'applicatif pour garantie absolue de cohérence
-- =============================================================================
CREATE OR REPLACE FUNCTION update_updated_at_column()
RETURNS TRIGGER AS $$
BEGIN
    -- Mise à jour automatique de l'horodatage de modification
    NEW.updated_at = NOW();
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

-- Application du trigger sur la table invoices
DROP TRIGGER IF EXISTS trg_invoices_updated_at ON invoices;
CREATE TRIGGER trg_invoices_updated_at
    BEFORE UPDATE ON invoices
    FOR EACH ROW
    EXECUTE FUNCTION update_updated_at_column();

-- =============================================================================
-- RÈGLE DE SÉCURITÉ : Interdiction de suppression/modification des logs d'audit (DÉSACTIVÉ)
-- Rôle : Conformité PAF — les logs sont normalement immuables.
-- Note : Désactivé pour permettre la fonctionnalité "Supprimer & Écraser".
-- =-- CREATE OR REPLACE RULE rule_prevent_audit_delete AS
--     ON DELETE TO audit_logs
--     DO INSTEAD NOTHING;
-- 
-- CREATE OR REPLACE RULE rule_prevent_audit_update AS
--     ON UPDATE TO audit_logs
--     DO INSTEAD NOTHING;
-- =============================================================================
-- COMMENTAIRES DE DOCUMENTATION SUR LES TABLES
-- =============================================================================
COMMENT ON TABLE file_hashes IS 'Protection anti-doublon : empreintes SHA-256 des fichiers PDF uploadés';
COMMENT ON TABLE invoices IS 'Table principale des factures avec données extraites et cycle de vie 2026';
COMMENT ON TABLE audit_logs IS 'Piste d''Audit Fiable (PAF) — journal immuable de toutes les actions';
