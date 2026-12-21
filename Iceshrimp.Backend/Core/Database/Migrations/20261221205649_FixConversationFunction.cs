using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace Iceshrimp.Backend.Core.Database.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(DatabaseContext))]
    [Migration("20261221205649_FixConversationFunction")]
    public partial class FixConversationFunction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                                 CREATE OR REPLACE FUNCTION public.conversations(user_id character varying)
                                  RETURNS SETOF note
                                  LANGUAGE sql
                                 AS $function$ 
                                 	SELECT DISTINCT ON (COALESCE("threadId", "id")) *
                                 	FROM
                                 		"note"
                                 	WHERE
                                 		("visibility" = 'specified'	AND ("visibleUserIds" @> array["user_id"]::varchar[] OR "userId" = "user_id"))
                                 	ORDER BY
                                 		COALESCE("threadId", "id") DESC,
                                 		"id" DESC
                                 $function$;
                                 """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
	        migrationBuilder.Sql("""
	                             CREATE OR REPLACE FUNCTION public.conversations(user_id character varying)
	                              RETURNS SETOF note
	                              LANGUAGE sql
	                             AS $function$ 
	                             	SELECT DISTINCT ON (COALESCE("threadId", "id")) *
	                             	FROM
	                             		"note"
	                             	WHERE
	                             		("visibility" = 'specified'	AND ("visibleUserIds" @> array["user_id"]::varchar[] OR "userId" = "user_id"))
	                             $function$;
	                             """);
        }
    }
}
