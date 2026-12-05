using System;
using System.Collections.Generic;
using System.Reflection;
using NLog;
using NUnit.Framework;
using NzbDrone.Common.Cache;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Core.HealthCheck;
using NzbDrone.Core.HealthCheck.Checks;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.MetadataSource;

namespace Chaptarr.Core.Test.HealthCheck
{
    [TestFixture]
    public class HealthCheckServiceFixture
    {
        private class ConfigProxy : DispatchProxy
        {
            protected override object Invoke(MethodInfo method, object[] args) =>
                method.Name == "get_MetadataServerUrl" ? "https://metadata.example" : throw new NotSupportedException(method.Name);
        }

        private class Localizer : ILocalizationService
        {
            public Dictionary<string, string> GetLocalizationDictionary() => throw new NotSupportedException();
            public string GetLocalizedString(string phrase) => "{0}: {1}, {2}";
            public string GetLocalizedString(string phrase, Dictionary<string, object> tokens) => throw new NotSupportedException();
        }

        [Test]
        public void should_read_live_metadata_status_between_scheduled_checks()
        {
            const string source = "https://metadata.example";
            var logger = LogManager.GetCurrentClassLogger();
            var cache = new CacheManager();
            var metadata = new MetadataServerHealthService(logger);
            var gate = new MetadataServerHealthGate(DispatchProxy.Create<IConfigService, ConfigProxy>(), metadata, logger);
            var check = new MetadataServerCheck(metadata, gate, new Localizer());
            var service = new HealthCheckService(new[] { check }, null, gate, null, cache, new RuntimeInfo(logger), logger);

            Assert.That(service.Results(), Is.Empty);

            metadata.ReportFailure(source, new TimeoutException("request timed out"));
            var warning = service.Results();
            Assert.That(warning, Has.Count.EqualTo(1));
            Assert.That(warning[0].Source, Is.EqualTo(typeof(MetadataServerCheck)));
            cache.GetCache<NzbDrone.Core.HealthCheck.HealthCheck>(typeof(HealthCheckService)).Set(nameof(MetadataServerCheck), warning[0]);

            metadata.ReportSuccess(source);
            Assert.That(service.Results(), Is.Empty);
        }
    }
}
