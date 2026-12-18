# Vendored NuGet packages

The build has no network access on its target machine, so every package the
solution restores is committed here and `nuget.config` (repository root) points
NuGet at this folder only. Each package keeps its own license, listed below.

Two entries (SQLitePCLRaw 2.0.3) are not linked into any build; NuGet reads
them while resolving sqlite-net-pcl's dependencies before choosing 2.1.13.

| Package | Version | License |
| --- | --- | --- |
| Alpaca.Markets | 7.0.1 | Apache-2.0 |
| coverlet.collector | 6.0.0 | MIT |
| Microsoft.ApplicationInsights | 2.23.0 | MIT |
| Microsoft.CodeCoverage | 18.0.0 | MIT |
| Microsoft.Data.Sqlite | 8.0.34 | MIT |
| Microsoft.Data.Sqlite.Core | 8.0.34 | MIT |
| Microsoft.Extensions.ApiDescription.Server | 6.0.5 | MIT |
| Microsoft.NET.Test.Sdk | 18.0.0 | MIT |
| Microsoft.OpenApi | 1.2.3 | MIT (license URL) |
| Microsoft.Testing.Extensions.Telemetry | 2.0.1 | MIT |
| Microsoft.Testing.Extensions.TrxReport.Abstractions | 2.0.1 | MIT |
| Microsoft.Testing.Extensions.VSTestBridge | 2.0.1 | MIT |
| Microsoft.Testing.Platform | 2.0.1 | MIT |
| Microsoft.Testing.Platform.MSBuild | 2.0.1 | MIT |
| Microsoft.TestPlatform.AdapterUtilities | 18.0.0 | MIT |
| Microsoft.TestPlatform.ObjectModel | 18.0.0 | MIT |
| Microsoft.TestPlatform.TestHost | 18.0.0 | MIT |
| MSTest.Analyzers | 4.0.1 | MIT |
| MSTest.TestAdapter | 4.0.1 | MIT |
| MSTest.TestFramework | 4.0.1 | MIT |
| Newtonsoft.Json | 13.0.1 | MIT |
| Newtonsoft.Json | 13.0.3 | MIT |
| Polly | 8.2.1 | BSD-3-Clause |
| Polly.Core | 8.2.1 | BSD-3-Clause |
| sqlite-net-pcl | 1.7.335 | MIT (LICENSE.txt in package) |
| SQLitePCLRaw.bundle_e_sqlite3 | 2.1.13 | Apache-2.0 |
| SQLitePCLRaw.bundle_green | 2.0.3 | Apache-2.0 |
| SQLitePCLRaw.core | 2.0.3 | Apache-2.0 |
| SQLitePCLRaw.core | 2.1.13 | Apache-2.0 |
| SQLitePCLRaw.lib.e_sqlite3 | 2.0.3 | Apache-2.0 |
| SQLitePCLRaw.lib.e_sqlite3 | 2.1.13 | Apache-2.0 |
| SQLitePCLRaw.provider.dynamic_cdecl | 2.0.3 | Apache-2.0 |
| SQLitePCLRaw.provider.e_sqlite3 | 2.1.13 | Apache-2.0 |
| Swashbuckle.AspNetCore | 6.5.0 | MIT |
| Swashbuckle.AspNetCore.Swagger | 6.5.0 | MIT |
| Swashbuckle.AspNetCore.SwaggerGen | 6.5.0 | MIT |
| Swashbuckle.AspNetCore.SwaggerUI | 6.5.0 | MIT |
| System.Collections.Immutable | 8.0.0 | MIT |
| System.Diagnostics.DiagnosticSource | 5.0.0 | MIT |
| System.IO.Pipelines | 8.0.0 | MIT |
| System.Memory | 4.5.3 | MIT (license URL) |
| System.Reflection.Metadata | 8.0.0 | MIT |
| System.Threading.Channels | 8.0.0 | MIT |
