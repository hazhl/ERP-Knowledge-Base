using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ErpKnowledgeBase.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchNormalizationFunction : Migration
    {

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        EXEC(N'
            CREATE OR ALTER FUNCTION dbo.NormalizeSearchText
            (
                @Text NVARCHAR(MAX)
            )
            RETURNS NVARCHAR(MAX)
            WITH SCHEMABINDING
            AS
            BEGIN
                DECLARE @Result NVARCHAR(MAX);

                SET @Result = COALESCE(@Text, N'''')
                    COLLATE Latin1_General_100_BIN2;


                -- Normalize Arabic Alef variants.

                SET @Result = REPLACE(@Result, N''أ'', N''ا'');
                SET @Result = REPLACE(@Result, N''إ'', N''ا'');
                SET @Result = REPLACE(@Result, N''آ'', N''ا'');
                SET @Result = REPLACE(@Result, N''ٱ'', N''ا'');


                -- Remove Arabic tatweel.

                SET @Result =
                    REPLACE(@Result, NCHAR(1600), N'''');


                -- Remove Arabic diacritics
                -- U+064B through U+065F.

                DECLARE @Code INT = 1611;

                WHILE @Code <= 1631
                BEGIN
                    SET @Result = REPLACE(
                        @Result,
                        NCHAR(@Code),
                        N''''
                    );

                    SET @Code = @Code + 1;
                END;


                -- Remove superscript Alef.

                SET @Result =
                    REPLACE(@Result, NCHAR(1648), N'''');


                -- Normalize whitespace.

                SET @Result = REPLACE(@Result, NCHAR(9), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(10), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(11), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(12), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(13), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(133), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(160), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(5760), N'' '');

                SET @Code = 8192;

                WHILE @Code <= 8202
                BEGIN
                    SET @Result = REPLACE(
                        @Result,
                        NCHAR(@Code),
                        N'' ''
                    );

                    SET @Code = @Code + 1;
                END;

                SET @Result = REPLACE(@Result, NCHAR(8232), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(8233), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(8239), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(8287), N'' '');
                SET @Result = REPLACE(@Result, NCHAR(12288), N'' '');


                -- Collapse repeated spaces.

                WHILE CHARINDEX(N''  '', @Result) > 0
                BEGIN
                    SET @Result =
                        REPLACE(@Result, N''  '', N'' '');
                END;


                -- Trim and normalize capitalization.

                RETURN UPPER(
                    LTRIM(RTRIM(@Result))
                    COLLATE Latin1_General_100_CI_AS
                );
            END;
        ');
        """);
        }



        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        DROP FUNCTION IF EXISTS dbo.NormalizeSearchText;
        """);
        }

    }
}
