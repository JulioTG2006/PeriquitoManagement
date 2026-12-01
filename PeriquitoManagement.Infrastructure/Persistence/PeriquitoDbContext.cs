using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using PeriquitoManagement.Domain.Entities;

namespace PeriquitoManagement.Infrastructure.Persistence;

public partial class PeriquitoDbContext : DbContext
{
    public PeriquitoDbContext(DbContextOptions<PeriquitoDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Category> Categories { get; set; }

    public virtual DbSet<Dish> Dishes { get; set; }

    public virtual DbSet<Ingredient> Ingredients { get; set; }

    public virtual DbSet<InventoryMovement> InventoryMovements { get; set; }

    public virtual DbSet<Order> Orders { get; set; }

    public virtual DbSet<OrderDetail> OrderDetails { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<Sale> Sales { get; set; }

    public virtual DbSet<Table> Tables { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<KitchenTicket> KitchenTickets { get; set; }

    public virtual DbSet<KitchenTicketLine> KitchenTicketLines { get; set; }

    public virtual DbSet<CashSession> CashSessions { get; set; }

    public virtual DbSet<CashMovement> CashMovements { get; set; }

    public virtual DbSet<UserSession> UserSessions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("categories_pkey");

            entity.ToTable("categories");

            entity.HasIndex(e => e.Name, "categories_name_key").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.Name)
                .HasMaxLength(80)
                .HasColumnName("name");
        });

        modelBuilder.Entity<Dish>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("dishes_pkey");

            entity.ToTable("dishes");

            entity.HasIndex(e => e.Name, "dishes_name_key").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.CategoryId).HasColumnName("category_id");
            entity.Property(e => e.Cost)
                .HasPrecision(12, 2)
                .HasColumnName("cost");
            entity.Property(e => e.Description)
                .HasMaxLength(500)
                .HasColumnName("description");
            entity.Property(e => e.IsAvailable)
                .HasDefaultValue(true)
                .HasColumnName("is_available");
            entity.Property(e => e.Name)
                .HasMaxLength(140)
                .HasColumnName("name");
            entity.Property(e => e.Price)
                .HasPrecision(12, 2)
                .HasColumnName("price");

            entity.HasOne(d => d.Category).WithMany(p => p.Dishes)
                .HasForeignKey(d => d.CategoryId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("dishes_category_id_fkey");
        });

        modelBuilder.Entity<Ingredient>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("ingredients_pkey");

            entity.ToTable("ingredients");

            entity.HasIndex(e => e.Name, "ingredients_name_key").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.CurrentStock)
                .HasPrecision(12, 3)
                .HasColumnName("current_stock");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.MinimumStock)
                .HasPrecision(12, 3)
                .HasColumnName("minimum_stock");
            entity.Property(e => e.Name)
                .HasMaxLength(120)
                .HasColumnName("name");
            entity.Property(e => e.UnitOfMeasure)
                .HasMaxLength(20)
                .HasColumnName("unit_of_measure");
        });

        modelBuilder.Entity<InventoryMovement>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("inventory_movements_pkey");

            entity.ToTable("inventory_movements");

            entity.HasIndex(e => new { e.IngredientId, e.OccurredAt }, "ix_inventory_movements_ingredient_occurred_at").IsDescending(false, true);

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.IngredientId).HasColumnName("ingredient_id");
            entity.Property(e => e.MovementType)
                .HasMaxLength(10)
                .HasColumnName("movement_type");
            entity.Property(e => e.OccurredAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("occurred_at");
            entity.Property(e => e.Quantity)
                .HasPrecision(12, 3)
                .HasColumnName("quantity");
            entity.Property(e => e.Reason)
                .HasMaxLength(250)
                .HasColumnName("reason");
            entity.Property(e => e.UserId).HasColumnName("user_id");

            entity.HasOne(d => d.Ingredient).WithMany(p => p.InventoryMovements)
                .HasForeignKey(d => d.IngredientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("inventory_movements_ingredient_id_fkey");

            entity.HasOne(d => d.User).WithMany(p => p.InventoryMovements)
                .HasForeignKey(d => d.UserId)
                .HasConstraintName("inventory_movements_user_id_fkey");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("orders_pkey");

            entity.ToTable("orders");

            entity.HasIndex(e => e.OrderedAt, "ix_orders_ordered_at");

            entity.HasIndex(e => e.WaiterId, "ix_orders_waiter_id");

            entity.HasIndex(e => e.TableId, "ux_orders_one_active_order_per_table")
                .IsUnique()
                .HasFilter("((table_id IS NOT NULL) AND ((status)::text = ANY ((ARRAY['Abierto'::character varying, 'EnPreparacion'::character varying, 'Listo'::character varying, 'Entregado'::character varying])::text[])))");

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.ClosedAt).HasColumnName("closed_at");
            entity.Property(e => e.CancellationReason).HasMaxLength(30).HasColumnName("cancellation_reason");
            entity.Property(e => e.CancellationDetails).HasMaxLength(500).HasColumnName("cancellation_details");
            entity.Property(e => e.CancellationNotes).HasMaxLength(500).HasColumnName("cancellation_notes");
            entity.Property(e => e.CancelledAt).HasColumnName("cancelled_at");
            entity.Property(e => e.CancelledByUserId).HasColumnName("cancelled_by_user_id");
            entity.Property(e => e.Notes)
                .HasMaxLength(1000)
                .HasColumnName("notes");
            entity.Property(e => e.OrderedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("ordered_at");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValueSql("'Abierto'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.TableId).HasColumnName("table_id");
            entity.Property(e => e.Total)
                .HasPrecision(12, 2)
                .HasColumnName("total");
            entity.Property(e => e.WaiterId).HasColumnName("waiter_id");

            entity.HasOne(d => d.Table).WithOne(p => p.Order)
                .HasForeignKey<Order>(d => d.TableId)
                .HasConstraintName("orders_table_id_fkey");

            entity.HasOne(d => d.Waiter).WithMany(p => p.Orders)
                .HasForeignKey(d => d.WaiterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("orders_waiter_id_fkey");
            entity.HasOne(e => e.CancelledByUser).WithMany().HasForeignKey(e => e.CancelledByUserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("orders_cancelled_by_user_id_fkey");
        });

        modelBuilder.Entity<OrderDetail>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("order_details_pkey");

            entity.ToTable("order_details");

            entity.HasIndex(e => e.DishId, "ix_order_details_dish_id");

            entity.HasIndex(e => e.OrderId, "ix_order_details_order_id");

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.DishId).HasColumnName("dish_id");
            entity.Property(e => e.CustomDescription).HasMaxLength(200).HasColumnName("custom_description");
            entity.Property(e => e.Observations).HasMaxLength(1000).HasColumnName("observations");
            entity.Property(e => e.OrderId).HasColumnName("order_id");
            entity.Property(e => e.Quantity).HasColumnName("quantity");
            entity.Property(e => e.Subtotal)
                .HasPrecision(12, 2)
                .HasComputedColumnSql("((quantity)::numeric * unit_price)", true)
                .HasColumnName("subtotal");
            entity.Property(e => e.UnitCost)
                .HasPrecision(12, 2)
                .HasColumnName("unit_cost");
            entity.Property(e => e.UnitPrice)
                .HasPrecision(12, 2)
                .HasColumnName("unit_price");

            entity.HasOne(d => d.Dish).WithMany(p => p.OrderDetails)
                .HasForeignKey(d => d.DishId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("order_details_dish_id_fkey");

            entity.HasOne(d => d.Order).WithMany(p => p.OrderDetails)
                .HasForeignKey(d => d.OrderId)
                .HasConstraintName("order_details_order_id_fkey");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("roles_pkey");

            entity.ToTable("roles");

            entity.HasIndex(e => e.Name, "roles_name_key").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.Name)
                .HasMaxLength(30)
                .HasColumnName("name");
        });

        modelBuilder.Entity<Sale>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("sales_pkey");

            entity.ToTable("sales");

            entity.HasIndex(e => e.SoldAt, "ix_sales_sold_at");

            entity.HasIndex(e => e.OrderId, "sales_order_id_key").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.GrossProfit)
                .HasPrecision(12, 2)
                .HasColumnName("gross_profit");
            entity.Property(e => e.OrderId).HasColumnName("order_id");
            entity.Property(e => e.SoldAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("sold_at");
            entity.Property(e => e.TotalAmount)
                .HasPrecision(12, 2)
                .HasColumnName("total_amount");
            entity.Property(e => e.PaymentMethod).HasMaxLength(10).HasColumnName("payment_method");
            entity.Property(e => e.ReceivedAmount).HasPrecision(12, 2).HasColumnName("received_amount");
            entity.Property(e => e.ChangeAmount).HasPrecision(12, 2).HasColumnName("change_amount");
            entity.Property(e => e.PaymentReference).HasMaxLength(100).HasColumnName("payment_reference");
            entity.Property(e => e.YapeConfirmed).HasColumnName("yape_confirmed");
            entity.Property(e => e.CashSessionId).HasColumnName("cash_session_id");

            entity.HasOne(d => d.Order).WithOne(p => p.Sale)
                .HasForeignKey<Sale>(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("sales_order_id_fkey");
            entity.HasOne(d => d.CashSession).WithMany(p => p.Sales).HasForeignKey(d => d.CashSessionId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("sales_cash_session_id_fkey");
        });

        modelBuilder.Entity<CashSession>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("cash_sessions_pkey");
            entity.ToTable("cash_sessions");
            entity.HasIndex(e => e.OpenedAt, "ix_cash_sessions_opened_at");
            entity.Property(e => e.Id).UseIdentityAlwaysColumn().HasColumnName("id");
            entity.Property(e => e.OpenedAt).HasColumnName("opened_at");
            entity.Property(e => e.OpenedByUserId).HasColumnName("opened_by_user_id");
            entity.Property(e => e.OpeningCash).HasPrecision(12, 2).HasColumnName("opening_cash");
            entity.Property(e => e.OpeningNotes).HasMaxLength(500).HasColumnName("opening_notes");
            entity.Property(e => e.ClosedAt).HasColumnName("closed_at");
            entity.Property(e => e.ClosedByUserId).HasColumnName("closed_by_user_id");
            entity.Property(e => e.CashSales).HasPrecision(12, 2).HasColumnName("cash_sales");
            entity.Property(e => e.YapeSales).HasPrecision(12, 2).HasColumnName("yape_sales");
            entity.Property(e => e.TotalSales).HasPrecision(12, 2).HasColumnName("total_sales");
            entity.Property(e => e.SalesCount).HasColumnName("sales_count");
            entity.Property(e => e.CashInflows).HasPrecision(12, 2).HasColumnName("cash_inflows");
            entity.Property(e => e.CashWithdrawals).HasPrecision(12, 2).HasColumnName("cash_withdrawals");
            entity.Property(e => e.ExpectedCash).HasPrecision(12, 2).HasColumnName("expected_cash");
            entity.Property(e => e.CountedCash).HasPrecision(12, 2).HasColumnName("counted_cash");
            entity.Property(e => e.VerifiedYape).HasPrecision(12, 2).HasColumnName("verified_yape");
            entity.Property(e => e.CashDifference).HasPrecision(12, 2).HasColumnName("cash_difference");
            entity.Property(e => e.YapeDifference).HasPrecision(12, 2).HasColumnName("yape_difference");
            entity.Property(e => e.ClosingNotes).HasMaxLength(500).HasColumnName("closing_notes");
            entity.Property(e => e.DifferenceReason).HasMaxLength(500).HasColumnName("difference_reason");
            entity.HasOne(e => e.OpenedByUser).WithMany().HasForeignKey(e => e.OpenedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.ClosedByUser).WithMany().HasForeignKey(e => e.ClosedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CashMovement>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("cash_movements_pkey");
            entity.ToTable("cash_movements");
            entity.HasIndex(e => new { e.CashSessionId, e.CreatedAt }, "ix_cash_movements_session_created_at");
            entity.Property(e => e.Id).UseIdentityAlwaysColumn().HasColumnName("id");
            entity.Property(e => e.CashSessionId).HasColumnName("cash_session_id");
            entity.Property(e => e.MovementType).HasMaxLength(10).HasColumnName("movement_type");
            entity.Property(e => e.Amount).HasPrecision(12, 2).HasColumnName("amount");
            entity.Property(e => e.Reason).HasMaxLength(250).HasColumnName("reason");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.HasOne(e => e.CashSession).WithMany(s => s.Movements).HasForeignKey(e => e.CashSessionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.CreatedByUser).WithMany().HasForeignKey(e => e.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("user_sessions_pkey");
            entity.ToTable("user_sessions");
            entity.HasIndex(e => e.RefreshTokenHash, "ux_user_sessions_refresh_token_hash").IsUnique();
            entity.HasIndex(e => new { e.UserId, e.RevokedAt, e.ExpiresAt }, "ix_user_sessions_user_active");
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.RefreshTokenHash).HasMaxLength(64).HasColumnName("refresh_token_hash");
            entity.Property(e => e.RoleName).HasMaxLength(30).HasColumnName("role_name");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.LastRefreshedAt).HasColumnName("last_refreshed_at");
            entity.Property(e => e.RevokedAt).HasColumnName("revoked_at");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("user_sessions_user_id_fkey");
        });

        modelBuilder.Entity<Table>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("tables_pkey");

            entity.ToTable("tables");

            entity.HasIndex(e => e.TableNumber, "tables_table_number_key").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.Capacity).HasColumnName("capacity");
            entity.Property(e => e.Status)
                .HasMaxLength(20)
                .HasDefaultValueSql("'Disponible'::character varying")
                .HasColumnName("status");
            entity.Property(e => e.TableNumber).HasColumnName("table_number");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("users_pkey");

            entity.ToTable("users");

            entity.HasIndex(e => e.Username, "users_username_key").IsUnique();

            entity.Property(e => e.Id)
                .UseIdentityAlwaysColumn()
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnName("created_at");
            entity.Property(e => e.FullName)
                .HasMaxLength(120)
                .HasColumnName("full_name");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(255)
                .HasColumnName("password_hash");
            entity.Property(e => e.RoleId).HasColumnName("role_id");
            entity.Property(e => e.Username)
                .HasMaxLength(60)
                .HasColumnName("username");

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("users_role_id_fkey");
        });

        modelBuilder.Entity<KitchenTicket>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("kitchen_tickets_pkey");
            entity.ToTable("kitchen_tickets");
            entity.HasIndex(e => new { e.OrderId, e.SequenceNumber }, "ux_kitchen_tickets_order_sequence").IsUnique();
            entity.HasIndex(e => e.IdempotencyKey, "ux_kitchen_tickets_idempotency_key").IsUnique();
            entity.Property(e => e.Id).UseIdentityAlwaysColumn().HasColumnName("id");
            entity.Property(e => e.OrderId).HasColumnName("order_id");
            entity.Property(e => e.SequenceNumber).HasColumnName("sequence_number");
            entity.Property(e => e.Type).HasMaxLength(20).HasColumnName("type");
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").HasColumnName("created_at");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.Property(e => e.IdempotencyKey).HasColumnName("idempotency_key");
            entity.Property(e => e.Reason).HasMaxLength(250).HasColumnName("reason");
            entity.HasOne(e => e.Order).WithMany().HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("kitchen_tickets_order_id_fkey");
            entity.HasOne(e => e.CreatedByUser).WithMany().HasForeignKey(e => e.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("kitchen_tickets_created_by_user_id_fkey");
        });

        modelBuilder.Entity<KitchenTicketLine>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("kitchen_ticket_lines_pkey");
            entity.ToTable("kitchen_ticket_lines");
            entity.HasIndex(e => e.KitchenTicketId, "ix_kitchen_ticket_lines_ticket_id");
            entity.Property(e => e.Id).UseIdentityAlwaysColumn().HasColumnName("id");
            entity.Property(e => e.KitchenTicketId).HasColumnName("kitchen_ticket_id");
            entity.Property(e => e.SourceOrderDetailId).HasColumnName("source_order_detail_id");
            entity.Property(e => e.Action).HasMaxLength(20).HasColumnName("action");
            entity.Property(e => e.ItemName).HasMaxLength(200).HasColumnName("item_name");
            entity.Property(e => e.Quantity).HasColumnName("quantity");
            entity.Property(e => e.PreviousQuantity).HasColumnName("previous_quantity");
            entity.Property(e => e.Observations).HasMaxLength(1000).HasColumnName("observations");
            entity.Property(e => e.PreviousObservations).HasMaxLength(1000).HasColumnName("previous_observations");
            entity.Property(e => e.ReferenceTicketId).HasColumnName("reference_ticket_id");
            entity.HasOne(e => e.KitchenTicket).WithMany(t => t.Lines).HasForeignKey(e => e.KitchenTicketId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("kitchen_ticket_lines_ticket_id_fkey");
            entity.HasOne(e => e.ReferenceTicket).WithMany().HasForeignKey(e => e.ReferenceTicketId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("kitchen_ticket_lines_reference_ticket_id_fkey");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
