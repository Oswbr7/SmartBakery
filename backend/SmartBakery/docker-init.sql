CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_history PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE TABLE categories (
        id uuid NOT NULL,
        name character varying(100) NOT NULL,
        description text,
        is_active boolean NOT NULL,
        created_at timestamp with time zone NOT NULL,
        updated_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_categories PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE TABLE model_versions (
        id uuid NOT NULL,
        version character varying(50) NOT NULL,
        algorithm character varying(100) NOT NULL,
        dataset_version character varying(100) NOT NULL,
        model_path text NOT NULL,
        status character varying(30) NOT NULL,
        training_date timestamp with time zone NOT NULL,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_model_versions PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE TABLE promotions (
        id uuid NOT NULL,
        name character varying(150) NOT NULL,
        description text,
        discount_percentage numeric(5,2) NOT NULL,
        start_date date NOT NULL,
        end_date date NOT NULL,
        is_active boolean NOT NULL,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_promotions PRIMARY KEY (id),
        CONSTRAINT ck_promotions_dates CHECK (end_date >= start_date),
        CONSTRAINT ck_promotions_discount_range CHECK (discount_percentage > 0 AND discount_percentage <= 100)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE TABLE roles (
        id uuid NOT NULL,
        name character varying(50) NOT NULL,
        description character varying(255),
        CONSTRAINT pk_roles PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE TABLE products (
        id uuid NOT NULL,
        category_id uuid NOT NULL,
        name character varying(150) NOT NULL,
        description text,
        price numeric(10,2) NOT NULL,
        is_active boolean NOT NULL,
        created_at timestamp with time zone NOT NULL,
        updated_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_products PRIMARY KEY (id),
        CONSTRAINT ck_products_price_positive CHECK (price > 0),
        CONSTRAINT fk_products_categories_category_id FOREIGN KEY (category_id) REFERENCES categories (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE TABLE users (
        id uuid NOT NULL,
        username character varying(100) NOT NULL,
        email character varying(255) NOT NULL,
        password_hash text NOT NULL,
        role_id uuid NOT NULL,
        is_active boolean NOT NULL,
        created_at timestamp with time zone NOT NULL,
        updated_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_users PRIMARY KEY (id),
        CONSTRAINT fk_users_roles_role_id FOREIGN KEY (role_id) REFERENCES roles (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE TABLE predictions (
        id uuid NOT NULL,
        product_id uuid NOT NULL,
        prediction_date date NOT NULL,
        predicted_quantity numeric(10,2) NOT NULL,
        model_version_id uuid NOT NULL,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_predictions PRIMARY KEY (id),
        CONSTRAINT ck_predictions_quantity_non_negative CHECK (predicted_quantity >= 0),
        CONSTRAINT fk_predictions_model_versions_model_version_id FOREIGN KEY (model_version_id) REFERENCES model_versions (id) ON DELETE RESTRICT,
        CONSTRAINT fk_predictions_products_product_id FOREIGN KEY (product_id) REFERENCES products (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE TABLE sales (
        id uuid NOT NULL,
        sale_date timestamp with time zone NOT NULL,
        user_id uuid NOT NULL,
        subtotal numeric(12,2) NOT NULL,
        discount_amount numeric(12,2) NOT NULL,
        total_amount numeric(12,2) NOT NULL,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_sales PRIMARY KEY (id),
        CONSTRAINT ck_sales_discount_non_negative CHECK (discount_amount >= 0),
        CONSTRAINT ck_sales_subtotal_non_negative CHECK (subtotal >= 0),
        CONSTRAINT ck_sales_total_consistent CHECK (total_amount = subtotal - discount_amount),
        CONSTRAINT ck_sales_total_non_negative CHECK (total_amount >= 0),
        CONSTRAINT fk_sales_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE TABLE sale_items (
        id uuid NOT NULL,
        sale_id uuid NOT NULL,
        product_id uuid NOT NULL,
        quantity integer NOT NULL,
        unit_price numeric(10,2) NOT NULL,
        discount_amount numeric(10,2) NOT NULL,
        subtotal numeric(12,2) NOT NULL,
        CONSTRAINT pk_sale_items PRIMARY KEY (id),
        CONSTRAINT ck_sale_items_discount_non_negative CHECK (discount_amount >= 0),
        CONSTRAINT ck_sale_items_quantity_positive CHECK (quantity > 0),
        CONSTRAINT ck_sale_items_subtotal_non_negative CHECK (subtotal >= 0),
        CONSTRAINT ck_sale_items_unit_price_non_negative CHECK (unit_price >= 0),
        CONSTRAINT fk_sale_items_products_product_id FOREIGN KEY (product_id) REFERENCES products (id) ON DELETE RESTRICT,
        CONSTRAINT fk_sale_items_sales_sale_id FOREIGN KEY (sale_id) REFERENCES sales (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    INSERT INTO roles (id, description, name)
    VALUES ('01920000-0000-7000-8000-000000000001', 'Full access: products, sales, models and users.', 'Admin');
    INSERT INTO roles (id, description, name)
    VALUES ('01920000-0000-7000-8000-000000000002', 'Registers sales and views products and predictions.', 'Employee');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE UNIQUE INDEX ix_categories_name ON categories (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_model_versions_status ON model_versions (status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE UNIQUE INDEX ix_model_versions_status1 ON model_versions (status) WHERE status = 'Production';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_model_versions_training_date ON model_versions (training_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE UNIQUE INDEX ix_model_versions_version ON model_versions (version);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_predictions_model_version_id ON predictions (model_version_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_predictions_prediction_date ON predictions (prediction_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_predictions_product_id ON predictions (product_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_products_category_id ON products (category_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_products_is_active ON products (is_active);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_products_name ON products (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE UNIQUE INDEX ix_roles_name ON roles (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_sale_items_product_id ON sale_items (product_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_sale_items_sale_id ON sale_items (sale_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_sales_sale_date ON sales (sale_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_sales_user_id ON sales (user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE UNIQUE INDEX ix_users_email ON users (email);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE INDEX ix_users_role_id ON users (role_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    CREATE UNIQUE INDEX ix_users_username ON users (username);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007162620_InitialCreate') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20261007162620_InitialCreate', '10.0.12');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007163636_FixModelVersionIndexNames') THEN
    ALTER INDEX ix_model_versions_status1 RENAME TO ux_model_versions_single_production;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261007163636_FixModelVersionIndexNames') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20261007163636_FixModelVersionIndexNames', '10.0.12');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261211164836_AddModelVersionMetrics') THEN
    ALTER TABLE model_versions ADD mae double precision;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261211164836_AddModelVersionMetrics') THEN
    ALTER TABLE model_versions ADD r2 double precision;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261211164836_AddModelVersionMetrics') THEN
    ALTER TABLE model_versions ADD rmse double precision;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261211164836_AddModelVersionMetrics') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20261211164836_AddModelVersionMetrics', '10.0.12');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261211170558_AddExperiments') THEN
    CREATE TABLE experiments (
        id uuid NOT NULL,
        name character varying(100) NOT NULL,
        dataset_version character varying(100) NOT NULL,
        rows integer NOT NULL,
        best_algorithm character varying(100) NOT NULL,
        features_json jsonb NOT NULL,
        hyperparameters_json jsonb NOT NULL,
        metrics_json jsonb NOT NULL,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_experiments PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261211170558_AddExperiments') THEN
    CREATE INDEX ix_experiments_created_at ON experiments (created_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261211170558_AddExperiments') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20261211170558_AddExperiments', '10.0.12');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218192705_AddPromotionsAndPriceHistory') THEN
    ALTER TABLE sales ADD promotion_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218192705_AddPromotionsAndPriceHistory') THEN
    CREATE TABLE product_price_history (
        id uuid NOT NULL,
        product_id uuid NOT NULL,
        old_price numeric(10,2) NOT NULL,
        new_price numeric(10,2) NOT NULL,
        changed_at timestamp with time zone NOT NULL,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_product_price_history PRIMARY KEY (id),
        CONSTRAINT fk_product_price_history_products_product_id FOREIGN KEY (product_id) REFERENCES products (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218192705_AddPromotionsAndPriceHistory') THEN
    CREATE INDEX ix_sales_promotion_id ON sales (promotion_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218192705_AddPromotionsAndPriceHistory') THEN
    CREATE INDEX ix_product_price_history_product_id_changed_at ON product_price_history (product_id, changed_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218192705_AddPromotionsAndPriceHistory') THEN
    ALTER TABLE sales ADD CONSTRAINT fk_sales_promotions_promotion_id FOREIGN KEY (promotion_id) REFERENCES promotions (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218192705_AddPromotionsAndPriceHistory') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20261218192705_AddPromotionsAndPriceHistory', '10.0.12');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218212236_AddProductStock') THEN
    ALTER TABLE products ADD stock integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218212236_AddProductStock') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20261218212236_AddProductStock', '10.0.12');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218212327_AddRefreshTokensAndLockout') THEN
    ALTER TABLE users ADD failed_login_attempts integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218212327_AddRefreshTokensAndLockout') THEN
    ALTER TABLE users ADD locked_until timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218212327_AddRefreshTokensAndLockout') THEN
    CREATE TABLE refresh_tokens (
        id uuid NOT NULL,
        user_id uuid NOT NULL,
        token_hash character varying(64) NOT NULL,
        expires_at timestamp with time zone NOT NULL,
        revoked_at timestamp with time zone,
        replaced_by_token_hash text,
        created_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_refresh_tokens PRIMARY KEY (id),
        CONSTRAINT fk_refresh_tokens_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218212327_AddRefreshTokensAndLockout') THEN
    CREATE UNIQUE INDEX ix_refresh_tokens_token_hash ON refresh_tokens (token_hash);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218212327_AddRefreshTokensAndLockout') THEN
    CREATE INDEX ix_refresh_tokens_user_id ON refresh_tokens (user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261218212327_AddRefreshTokensAndLockout') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20261218212327_AddRefreshTokensAndLockout', '10.0.12');
    END IF;
END $EF$;
COMMIT;

