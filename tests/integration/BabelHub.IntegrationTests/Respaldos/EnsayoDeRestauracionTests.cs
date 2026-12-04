using System.Text;
using System.Text.RegularExpressions;
using Amazon.S3.Model;
using BabelHub.IntegrationTests.VmAux;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace BabelHub.IntegrationTests.Respaldos;

/// <summary>
/// El ensayo de restauración de principio a fin (spike T01; PLA-10, PLA-17, AC-PLA-10): <c>scripts/ensayo-de-restauracion.sh</c> baja del almacén
/// (aquí un doble de R2 compatible con S3) la copia diaria cifrada y el archivo de cambios, los descifra con la copia de la clave, restaura en un
/// PostgreSQL desechable (el motor «local» de la «VM de ensayo»: un contenedor de la imagen publicada, sin Docker anidado), comprueba la
/// integridad, mide el RPO y el RTO, escribe el informe y la constancia (solo contadores) y destruye lo restaurado. La clave que descifra y las
/// credenciales del almacén no deben aparecer en ninguna salida ni en ningún archivo; las guardas (agente, clave ajena, copia alterada, carpeta de
/// trabajo ya usada) cortan antes de restaurar nada. Con Docker real (el motor por defecto) lo verifica la persona responsable con la guía §15.4.
/// </summary>
[Collection(RespaldosCollection.Nombre)]
[Trait("Categoria", Categorias.Lanzamiento)]
[Trait("Categoria", Categorias.Guiones)]
public sealed class EnsayoDeRestauracionTests(RespaldosFixture entorno) : IAsyncLifetime
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(2);

    private IContainer _maquina = null!;

    public async Task InitializeAsync()
    {
        var lector = new StringBuilder()
            .AppendLine("# las credenciales de respaldos-lector (aquí las del doble del almacén)")
            .AppendLine("export RCLONE_CONFIG_LECTOR_TYPE=s3")
            .AppendLine("export RCLONE_CONFIG_LECTOR_PROVIDER=Other")
            .AppendLine("export RCLONE_CONFIG_LECTOR_REGION=us-east-1")
            .AppendLine("export RCLONE_CONFIG_LECTOR_ENDPOINT=http://almacen:9000")
            .AppendLine($"export RCLONE_CONFIG_LECTOR_ACCESS_KEY_ID={entorno.ClaveDeAccesoDelAlmacen}")
            .AppendLine($"export RCLONE_CONFIG_LECTOR_SECRET_ACCESS_KEY=\"{entorno.ClaveSecretaDelAlmacen}\"")
            .ToString();
        var raiz = EntornoDeVmAux.RaizDelRepositorio();
        var builder = new ContainerBuilder(entorno.Etiqueta)
            .WithNetwork(entorno.Red)
            .WithEntrypoint("sleep", "3600")
            .WithCreateParameterModifier(p => p.User = "root")
            .WithResourceMapping(Encoding.UTF8.GetBytes(RestauracionDeEnsayoTests.CustodiaDePrueba(entorno.Destinatario)), "/tmp/custodia.md")
            .WithResourceMapping(Encoding.UTF8.GetBytes(entorno.Identidad + "\n"), "/tmp/identidad.txt")
            .WithResourceMapping(Encoding.UTF8.GetBytes(lector), "/tmp/lector.env")
            .WithResourceMapping(File.ReadAllBytes(Path.Combine(raiz, "infra", "respaldos", "ensayo-comprobaciones.sql")), "/opt/infra/respaldos/ensayo-comprobaciones.sql")
            .WithResourceMapping(Encoding.UTF8.GetBytes("local all postgres peer\nlocal replication postgres peer\n"), "/tmp/hba.conf");
        foreach (var script in new[] { "ensayo-de-restauracion.sh", "descifrar-respaldo.sh", "descifrar-wal.sh", "extraer-respaldo.sh" })
        {
            builder = builder.WithResourceMapping(File.ReadAllBytes(Path.Combine(raiz, "scripts", script)), "/opt/scripts/" + script);
        }

        _maquina = builder.Build();
        await _maquina.StartAsync();
        // La clave de la copia fuera de línea y las credenciales: solo del usuario que ensaya, como exige el script (permisos 600).
        await Exigir("apk add --no-cache tar >/dev/null 2>&1; chown postgres:postgres /tmp/identidad.txt /tmp/lector.env && chmod 600 /tmp/identidad.txt /tmp/lector.env && chmod 0644 /tmp/custodia.md && chmod -R a+rX /opt && tar --version | head -n 1 | grep -q 'GNU tar' && age-keygen 2>/dev/null | grep AGE-SECRET-KEY > /tmp/otra-clave.txt && chown postgres:postgres /tmp/otra-clave.txt && chmod 600 /tmp/otra-clave.txt");
    }

    public async Task DisposeAsync() => await _maquina.DisposeAsync();

    private async Task<ExecResult> Exigir(string orden)
    {
        var resultado = await _maquina.ExecAsync(["bash", "-c", orden]);
        Assert.True(resultado.ExitCode == 0, $"falló «{orden}»:\n{resultado.Stdout}\n{resultado.Stderr}");
        return resultado;
    }

    /// <summary>Corre el ensayo como el usuario postgres de la «VM de ensayo», con el motor local y una carpeta de trabajo y de informes propias de la prueba.</summary>
    private async Task<(ExecResult Resultado, string Informes)> Ensayar(string nombre, string argumentos, string antes = "", string entrada = "< /tmp/identidad.txt")
    {
        var informes = $"/tmp/informes-{nombre}";
        var orden = $"{antes}bash /opt/scripts/ensayo-de-restauracion.sh --trabajo /tmp/ensayo-{nombre} --volumen-cifrado --lector /tmp/lector.env --custodia /tmp/custodia.md --motor local --informe {informes} {argumentos} {entrada}";
        return (await _maquina.ExecAsync(["su", "-s", "/bin/bash", "postgres", "-c", orden]), informes);
    }

    private async Task<string> Constancia(string informes) => (await Exigir($"cat {informes}/*-T01-constancia.md")).Stdout;

    private async Task<string> InformeLocal(string informes) => (await Exigir($"cat {informes}/*-T01-informe.md")).Stdout;

    private async Task EnElPrimario(string sentencia)
    {
        var resultado = await entorno.Psql("ecommerce", sentencia);
        Assert.True(resultado.ExitCode == 0, resultado.Stderr);
    }

    private async Task<string> ConsultaAlPrimario(string sentencia)
    {
        var resultado = await entorno.Psql("ecommerce", sentencia);
        Assert.True(resultado.ExitCode == 0, resultado.Stderr);
        return resultado.Stdout.Trim();
    }

    /// <summary>
    /// Una base con las tablas clave (un pedido y un pago antes de la copia) y la copia bajo demanda; después, dos pedidos más y un latido nuevo,
    /// que solo el archivo de cambios puede traer. Devuelve la clave de la copia del clúster.
    /// </summary>
    private async Task<string> PrepararElOrigen() => (await PrepararElOrigenConCorte()).Copia;

    /// <summary>Lo mismo, y además el último segmento que contiene lo anterior a la copia: un segmento más allá empieza lo posterior.</summary>
    private async Task<(string Copia, string SegmentoDeLaCopia)> PrepararElOrigenConCorte()
    {
        await EnElPrimario(
            "CREATE SCHEMA IF NOT EXISTS pedidos; CREATE SCHEMA IF NOT EXISTS pagos; CREATE SCHEMA IF NOT EXISTS plataforma;"
            + "CREATE TABLE IF NOT EXISTS pedidos.pedidos(id serial PRIMARY KEY, creado_en timestamptz NOT NULL DEFAULT now(), estado text NOT NULL);"
            + "CREATE TABLE IF NOT EXISTS pagos.intentos(id serial PRIMARY KEY, iniciado_en timestamptz NOT NULL DEFAULT now(), estado text NOT NULL);"
            + "CREATE TABLE IF NOT EXISTS plataforma.latido(id smallint PRIMARY KEY, instante timestamptz NOT NULL, numero bigint NOT NULL);"
            + "TRUNCATE pedidos.pedidos, pagos.intentos, plataforma.latido;"
            + "INSERT INTO pedidos.pedidos(estado) VALUES ('confirmado'); INSERT INTO pagos.intentos(estado) VALUES ('aprobado'); INSERT INTO plataforma.latido VALUES (1, clock_timestamp(), 1)");
        var respaldo = await entorno.Respaldar("--bajo-demanda");
        Assert.True(respaldo.Ejecucion.ExitCode == 0, respaldo.Ejecucion.Stderr);
        var copia = respaldo.Diarios.Single(k => !k.Contains("-config-", StringComparison.Ordinal));
        // El último segmento de la copia (pg_basebackup ya cerró el suyo, así que se mira el anterior al actual): lo que sigue va al siguiente.
        var segmentoDeLaCopia = await ConsultaAlPrimario("SELECT pg_walfile_name(pg_current_wal_lsn() - 1)");
        await ConsultaAlPrimario("SELECT pg_switch_wal()");
        await Task.Delay(1500);
        await EnElPrimario("INSERT INTO pedidos.pedidos(estado) VALUES ('confirmado'), ('despachado'); UPDATE plataforma.latido SET instante = clock_timestamp(), numero = 2");
        await ArchivarHastaAqui();
        return (copia, segmentoDeLaCopia);
    }

    /// <summary>Cierra el segmento actual y espera a que quede archivado.</summary>
    private async Task ArchivarHastaAqui()
    {
        var segmento = await ConsultaAlPrimario("SELECT pg_walfile_name(pg_current_wal_lsn())");
        await ConsultaAlPrimario("SELECT pg_switch_wal()");
        for (var intento = 0; intento < 120; intento++)
        {
            if (await ConsultaAlPrimario($"SELECT count(*) FROM pg_stat_archiver WHERE length(last_archived_wal) = 24 AND left(last_archived_wal, 8) = '{segmento[..8]}' AND last_archived_wal >= '{segmento}'") == "1")
            {
                return;
            }

            await Task.Delay(500);
        }

        Assert.Fail($"el segmento {segmento} no se archivó a tiempo");
    }

    private void NoFiltraSecretos(string salida)
    {
        Assert.DoesNotContain(entorno.Identidad, salida, StringComparison.Ordinal);
        Assert.DoesNotContain(entorno.ClaveSecretaDelAlmacen, salida, StringComparison.Ordinal);
        Assert.DoesNotContain(entorno.ClaveDeAccesoDelAlmacen, salida, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PLA-10")]
    [Trait("Criterio", "AC-PLA-17")]
    public async Task ConElArchivoDeCambios_RestauraLoAnteriorYLoPosteriorALaCopia_MideRpoYRto_YDestruyeLoRestaurado()
    {
        var copia = await PrepararElOrigen();

        var (ensayo, informes) = await Ensayar("con-archivo", $"--copia {copia}");

        var salida = ensayo.Stdout + ensayo.Stderr;
        Assert.True(ensayo.ExitCode == 0, salida);
        Assert.Matches(new Regex(@"^ CONVERGE", RegexOptions.Multiline, Limite), ensayo.Stdout);
        Assert.DoesNotContain("NO CONVERGE", salida, StringComparison.Ordinal);
        var constancia = await Constancia(informes);
        // Los dos pedidos de después de la copia solo llegan por el archivo de cambios; lo anterior, por la copia.
        Assert.Contains("ecommerce.pedidos.pedidos=3", constancia, StringComparison.Ordinal);
        Assert.Contains("ecommerce.pagos.intentos=1", constancia, StringComparison.Ordinal);
        Assert.Contains("pg_amcheck (todas las bases) | ok", constancia, StringComparison.Ordinal);
        Assert.Contains("**RPO medido** (con archivo de cambios; objetivo ≤ 15 min)", constancia, StringComparison.Ordinal);
        Assert.Contains("**RTO medido**", constancia, StringComparison.Ordinal);
        var rpo = Regex.Match(constancia, @"ecommerce (\d+) s", RegexOptions.None, Limite);
        Assert.True(rpo.Success && int.Parse(rpo.Groups[1].Value) < 900, "el RPO medido debe ser menor de 15 minutos:\n" + constancia);
        Assert.Matches(new Regex(@"Último pedido \(instante, estado\), «ecommerce» \| \d{4}-\d{2}-\d{2} [\d:.]+\+00 · (confirmado|despachado)", RegexOptions.None, Limite), constancia);

        // Lo versionable no lleva sumas, identificadores ni correos; el nombre de la copia solo está en el informe local.
        Assert.DoesNotMatch(new Regex(@"\b[0-9a-fA-F]{32,}\b", RegexOptions.None, Limite), constancia);
        Assert.DoesNotMatch(new Regex(@"[\w.+-]+@[\w-]+\.[\w.-]+", RegexOptions.None, Limite), constancia);
        Assert.DoesNotContain(copia, constancia, StringComparison.Ordinal);
        var informeLocal = await InformeLocal(informes);
        Assert.Contains(copia, informeLocal, StringComparison.Ordinal);
        NoFiltraSecretos(salida + constancia + informeLocal);

        // Lo restaurado y lo descargado desaparecen; solo quedan los informes.
        var restos = await _maquina.ExecAsync(["sh", "-c", "test ! -e /tmp/ensayo-con-archivo && echo limpio"]);
        Assert.Equal("limpio", restos.Stdout.Trim());
        var procesos = await _maquina.ExecAsync(["sh", "-c", "ps aux | grep -c '[p]ostgres -D /tmp/ensayo'"]);
        Assert.Equal("0", procesos.Stdout.Trim());
    }

    [Fact]
    [Trait("Criterio", "AC-PLA-10")]
    public async Task SinElArchivoDeCambios_QuedaEnElInstanteDeLaCopia_YElRpoEsLaAntiguedadDeLaCopia()
    {
        var copia = await PrepararElOrigen();

        var (ensayo, informes) = await Ensayar("sin-archivo", $"--copia {copia} --sin-wal");

        var salida = ensayo.Stdout + ensayo.Stderr;
        Assert.True(ensayo.ExitCode == 0, salida);
        var constancia = await Constancia(informes);
        Assert.Contains("ecommerce.pedidos.pedidos=1", constancia, StringComparison.Ordinal);
        Assert.Contains("**RPO medido** (solo la copia; objetivo ≤ 24 h)", constancia, StringComparison.Ordinal);
        Assert.Contains("no se usó (vía B", constancia, StringComparison.Ordinal);
        NoFiltraSecretos(salida + constancia);
    }

    [Fact]
    [Trait("Criterio", "AC-PLA-10")]
    public async Task ConHastaSoloRecuperaHastaEseSegmento_YElRpoNoSeEvalua()
    {
        var (copia, segmentoDeLaCopia) = await PrepararElOrigenConCorte();

        var (ensayo, informes) = await Ensayar("hasta", $"--copia {copia} --hasta {segmentoDeLaCopia}");

        var salida = ensayo.Stdout + ensayo.Stderr;
        Assert.True(ensayo.ExitCode == 0, salida);
        Assert.Contains("con --hasta el archivo de cambios se corta a propósito", salida, StringComparison.Ordinal);
        var constancia = await Constancia(informes);
        // Se aplicaron los segmentos hasta el de la copia y no los pedidos de después.
        Assert.Contains($" a {segmentoDeLaCopia}, ", constancia, StringComparison.Ordinal);
        Assert.True(constancia.Contains("ecommerce.pedidos.pedidos=1", StringComparison.Ordinal), constancia);
    }

    [Fact]
    [Trait("Criterio", "AC-PLA-17")]
    public async Task LasGuardas_CortanAntesDeRestaurarNada()
    {
        var copia = await PrepararElOrigen();

        // Un agente o una integración continua en el entorno: se niega.
        var agente = (await Ensayar("agente", $"--copia {copia}", antes: "CLAUDECODE=1 ")).Resultado;
        Assert.Equal(2, agente.ExitCode);
        Assert.Contains("hay un agente o una integración continua", agente.Stderr, StringComparison.Ordinal);

        // La clave ajena a la custodia: no se descifra nada.
        var ajena = (await Ensayar("clave-ajena", $"--copia {copia}", entrada: "< /tmp/otra-clave.txt")).Resultado;
        Assert.Equal(3, ajena.ExitCode);
        Assert.Contains("NO corresponde al destinatario registrado en la custodia", ajena.Stderr, StringComparison.Ordinal);

        // Una copia cuya suma no es la de su nombre (alterada o dañada): se rechaza tras bajarla y no se descifra.
        var falsa = $"2026-01-01/000000-{new string('a', 64)}.tar.zst.age";
        await entorno.S3.PutObjectAsync(new PutObjectRequest { BucketName = RespaldosFixture.Diarios, Key = falsa, InputStream = new MemoryStream(await entorno.Descargar(RespaldosFixture.Diarios, copia)) });
        var alterada = (await Ensayar("alterada", $"--copia {falsa}")).Resultado;
        Assert.Equal(1, alterada.ExitCode);
        Assert.Contains("NO coincide con la suma de su nombre", alterada.Stderr, StringComparison.Ordinal);

        // Una copia que no existe, una carpeta de trabajo ya usada, sin declarar el volumen cifrado y combinaciones inválidas.
        var inexistente = $"2026-01-02/000000-{new string('b', 64)}.tar.zst.age";
        Assert.Equal(1, (await Ensayar("inexistente", $"--copia {inexistente}")).Resultado.ExitCode);
        await Exigir("mkdir -p /tmp/ensayo-usada && echo x > /tmp/ensayo-usada/algo && chown -R postgres /tmp/ensayo-usada");
        var usada = (await Ensayar("usada", $"--copia {copia}")).Resultado;
        Assert.Equal(2, usada.ExitCode);
        var sinVolumen = await _maquina.ExecAsync(["su", "-s", "/bin/bash", "postgres", "-c",
            $"bash /opt/scripts/ensayo-de-restauracion.sh --trabajo /tmp/ensayo-sin-volumen --lector /tmp/lector.env --custodia /tmp/custodia.md --motor local --copia {copia} < /tmp/identidad.txt"]);
        Assert.Equal(2, sinVolumen.ExitCode);
        Assert.Contains("--volumen-cifrado", sinVolumen.Stderr, StringComparison.Ordinal);
        Assert.Equal(2, (await Ensayar("incompatibles", $"--copia {copia} --sin-wal --hasta {new string('0', 24)}")).Resultado.ExitCode);
        Assert.Equal(2, (await Ensayar("la-clave-no-es-argumento", $"--copia {copia} --clave-privada algo")).Resultado.ExitCode);

        // Nada de lo anterior dejó restos ni imprimió la clave o las credenciales.
        foreach (var carpeta in new[] { "agente", "clave-ajena", "alterada", "inexistente", "incompatibles" })
        {
            var resto = await _maquina.ExecAsync(["sh", "-c", $"test ! -e /tmp/ensayo-{carpeta} && echo limpio"]);
            Assert.Equal("limpio", resto.Stdout.Trim());
        }

        NoFiltraSecretos(agente.Stdout + agente.Stderr + ajena.Stdout + ajena.Stderr + alterada.Stdout + alterada.Stderr + usada.Stdout + usada.Stderr);
    }
}
