namespace Vairas.SchoolManagement.Tests.Database;

/// <summary>What the database itself guarantees: row-level security, constraints, immutable history and the schema.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class SchoolDatabaseTests : IntegrationTestBase
{
    [Test]
    public async Task Deactivation_reviews_use_real_discovery_and_are_tenant_scoped_and_append_only()
    {
        var school = await Env.SeedSchool();
        var user = Guid.NewGuid();
        var membership = Guid.NewGuid();
        await using (var db = Env.OwnerDb())
        {
            var operation = await db.Set<SchoolOperation>()
                .Where(x => x.SchoolId == school)
                .Select(x => x.OperationId)
                .FirstAsync();
            db.Add(
                new SchoolMembership
                {
                    SchoolId = school,
                    MembershipId = membership,
                    UserId = user,
                    Role = SchoolRole.Teacher,
                    Revision = 1,
                    StartedAt = DateTimeOffset.UtcNow.AddMinutes(-1),
                    LastOperationId = operation,
                }
            );
            await db.SaveChangesAsync();
        }
        await using var persistence = new ServiceCollection()
            .AddPersistence(_ => Env.SchoolRuntime)
            .BuildServiceProvider();
        await using var services = persistence.CreateAsyncScope();
        var service = ActivatorUtilities.CreateInstance<UserDeactivationService>(
            services.ServiceProvider,
            new TestActivity { Profiles = new(user, "Inactive", 2, null, Guid.NewGuid(), null) }.Object
        );
        var message = new UserDeactivatedEvent(Guid.NewGuid(), user, 2, DateTimeOffset.UtcNow, new string('d', 64));
        Assert.That(
            await service.ConsumeUserDeactivatedAsync(message, default),
            Is.EqualTo(new DeactivationOutcomeDto("ReviewsRaised", 1))
        );
        Assert.That(
            await service.ConsumeUserDeactivatedAsync(message, default),
            Is.EqualTo(new DeactivationOutcomeDto("ReviewsRaised", 1))
        );
        await using (var db = Env.OwnerDb())
        {
            var review = await db.Set<MembershipReview>().SingleAsync(x => x.TargetId == membership);
            Assert.That((review.SchoolId, review.SubjectRole), Is.EqualTo((school, "Teacher")));
            Assert.That(
                await db.Set<SchoolMembership>()
                    .Where(x => x.MembershipId == membership)
                    .Select(x => x.EndedAt)
                    .SingleAsync(),
                Is.Null
            );
        }
        var unitOfWork = services.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await using (await unitOfWork.BeginTransactionAsync(Guid.NewGuid(), false, default))
        {
            var visible = services.ServiceProvider.GetRequiredService<SchoolDbContext>().MembershipReviews;
            Assert.That(await visible.ToArrayAsync(), Is.Empty);
        }

        var scope = $"SELECT set_config('vairas.school_id','{school}',false);";
        await IntegrationEnvironment.Sql(
            Env.SchoolRuntime,
            scope
                + $"UPDATE membership_review SET resolved_at=clock_timestamp(),resolved_by_user_id='{Guid.NewGuid()}',resolution_note='Ended' WHERE target_id='{membership}'"
        );
        Assert.ThrowsAsync<PostgresException>(async () =>
            await IntegrationEnvironment.Sql(
                Env.SchoolRuntime,
                scope + $"UPDATE membership_review SET resolution_note='Rewritten' WHERE target_id='{membership}'"
            )
        );
        Assert.ThrowsAsync<PostgresException>(async () =>
            await IntegrationEnvironment.Sql(
                Env.SchoolRuntime,
                scope + $"DELETE FROM membership_review WHERE target_id='{membership}'"
            )
        );
        Assert.ThrowsAsync<PostgresException>(async () =>
            await IntegrationEnvironment.Sql(
                Env.SchoolOwner,
                $"UPDATE integration_inbox SET outcome='Forged' WHERE event_id='{message.EventId}'"
            )
        );
    }

    [Test]
    public async Task Enum_columns_are_text_and_each_refuses_a_value_outside_its_list()
    {
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolOwner,
                "SELECT count(*) FROM pg_type t JOIN pg_namespace n ON n.oid=t.typnamespace WHERE n.nspname='public' AND t.typtype='e'"
            ),
            Is.EqualTo("0")
        );
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolOwner,
                "SELECT count(*) FROM pg_constraint WHERE connamespace='public'::regnamespace AND contype='c' AND conname LIKE '%\\_known'"
            ),
            Is.EqualTo("12")
        );
        var school = await Env.SeedSchool();

        var refused = Assert.ThrowsAsync<PostgresException>(async () =>
            await IntegrationEnvironment.Sql(
                Env.SchoolRuntime,
                $"SELECT set_config('vairas.school_id','{school}',false);UPDATE school SET status='Closed' WHERE school_id='{school}'"
            )
        );

        Assert.That(refused!.SqlState, Is.EqualTo(PostgresErrorCodes.CheckViolation));
        Assert.That(refused.ConstraintName, Is.EqualTo("school_status_known"));
    }

    [Test]
    public async Task Runtime_RLS_has_no_scope_leak_and_cannot_delete_or_create_objects()
    {
        var school = await Env.SeedSchool();
        var other = await Env.SeedSchool();
        Assert.That(
            await IntegrationEnvironment.Scalar(Env.SchoolRuntime, "SELECT count(*) FROM school"),
            Is.EqualTo("0")
        );
        await using (var connection = new NpgsqlConnection(Env.SchoolRuntime))
        {
            await connection.OpenAsync();
            await using var tx = await connection.BeginTransactionAsync();
            await using var scope = new NpgsqlCommand(
                "SELECT set_config('vairas.school_id',@school,true)",
                connection,
                tx
            );
            scope.Parameters.AddWithValue("school", school.ToString("D"));
            await scope.ExecuteNonQueryAsync();
            await using var count = new NpgsqlCommand("SELECT count(*) FROM school", connection, tx);
            Assert.That((long)(await count.ExecuteScalarAsync())!, Is.EqualTo(1));
            await tx.RollbackAsync();
        }
        Assert.That(
            await IntegrationEnvironment.Scalar(Env.SchoolRuntime, "SELECT count(*) FROM school"),
            Is.EqualTo("0")
        );
        var error = Assert.ThrowsAsync<PostgresException>(async () =>
            await IntegrationEnvironment.Sql(Env.SchoolRuntime, "DELETE FROM school")
        )!;
        Assert.That(error.SqlState, Is.EqualTo("42501"));
        Assert.That(
            await IntegrationEnvironment.Scalar(Env.SchoolRuntime, "SELECT has_schema_privilege('public','CREATE')"),
            Is.EqualTo("False")
        );
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolRuntime,
                "SELECT has_database_privilege(current_database(),'TEMP')"
            ),
            Is.EqualTo("False")
        );
        var create = Assert.ThrowsAsync<PostgresException>(async () =>
            await IntegrationEnvironment.Sql(Env.SchoolRuntime, "CREATE TABLE public.forbidden_runtime_table(id uuid)")
        )!;
        Assert.That(create.SqlState, Is.EqualTo("42501"));
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolRuntime,
                "SELECT count(*) FROM pg_tables WHERE schemaname='public' AND rowsecurity AND tablename NOT IN ('school_coordination','school_learning_outbox','membership_review')"
            ),
            Is.EqualTo("13")
        );
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolRuntime,
                "SELECT string_agg(tablename||':'||rowsecurity,',' ORDER BY tablename) FROM pg_tables WHERE schemaname='public' AND tablename IN ('membership_review','integration_inbox')"
            ),
            Is.EqualTo("integration_inbox:false,membership_review:true")
        );
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolRuntime,
                "SELECT rowsecurity FROM pg_tables WHERE schemaname='public' AND tablename='school_learning_outbox'"
            ),
            Is.EqualTo("True")
        );
    }

    [Test]
    public async Task Native_overlap_and_immutable_evidence_are_enforced()
    {
        var school = await Env.SeedSchool();
        await using var db = Env.OwnerDb();
        var membership = await db.Set<SchoolMembership>().SingleAsync(x => x.SchoolId == school);
        var operation = membership.LastOperationId;
        await using (var duplicate = Env.OwnerDb())
        {
            duplicate.Add(
                new SchoolMembership
                {
                    SchoolId = school,
                    MembershipId = Guid.NewGuid(),
                    UserId = membership.UserId,
                    Role = membership.Role,
                    StartedAt = membership.StartedAt.AddSeconds(1),
                    Revision = 1,
                    LastOperationId = operation,
                }
            );
            var error = Assert.ThrowsAsync<DbUpdateException>(async () => await duplicate.SaveChangesAsync())!;
            Assert.That((error.InnerException as PostgresException)?.SqlState, Is.EqualTo("23P01"));
        }
        using var created = await Env.Request(
            HttpMethod.Post,
            $"/api/v1/schools/{school}/groups",
            Env.Administrator,
            new { name = "Empty" },
            Guid.NewGuid()
        );
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), await created.Content.ReadAsStringAsync());
        var group = (await created.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("resource")
            .GetProperty("groupId")
            .GetGuid();
        var immutable = Assert.ThrowsAsync<PostgresException>(async () =>
            await IntegrationEnvironment.Sql(
                Env.SchoolOwner,
                $"UPDATE group_roster_revision SET recorded_at=clock_timestamp() WHERE group_id='{group}'"
            )
        )!;
        Assert.That(immutable.SqlState, Is.EqualTo("23514"));
    }

    [Test]
    public async Task EF_snapshot_and_canonical_column_types_match_the_migrated_database()
    {
        await using var db = Env.OwnerDb();
        Assert.That(db.Database.HasPendingModelChanges(), Is.False);
        var columns = await IntegrationEnvironment.Scalar(
            Env.SchoolOwner,
            "SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name NOT IN ('__EFMigrationsHistory','school_coordination','school_learning_outbox','membership_review','integration_inbox')"
        );
        Assert.That(columns, Is.EqualTo("137"));
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolOwner,
                "SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name='school_learning_outbox'"
            ),
            Is.EqualTo("13")
        );
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolOwner,
                "SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name IN ('membership_review','integration_inbox')"
            ),
            Is.EqualTo("19")
        );
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolOwner,
                "SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name='school_coordination'"
            ),
            Is.EqualTo("14")
        );
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolRuntime,
                "SELECT rowsecurity FROM pg_tables WHERE schemaname='public' AND tablename='school_coordination'"
            ),
            Is.EqualTo("True")
        );
        Assert.That(
            await IntegrationEnvironment.Scalar(
                Env.SchoolOwner,
                "SELECT count(*) FROM pg_constraint WHERE contype='x'"
            ),
            Is.EqualTo("4")
        );
    }
}
