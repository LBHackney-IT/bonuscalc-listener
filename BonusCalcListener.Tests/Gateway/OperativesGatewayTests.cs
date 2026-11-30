using BonusCalcListener.Gateway;
using BonusCalcListener.Gateway.Interfaces;
using BonusCalcListener.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BonusCalcListener.Tests.Gateway
{
    public class OperativesGatewayTests : DatabaseTests
    {
        private Mock<ILogger<OperativesGateway>> _loggerMock;
        private OperativesGateway _classUnderTest;

        [SetUp]
        public void Setup()
        {
            _loggerMock = new Mock<ILogger<OperativesGateway>>();
            _classUnderTest = new OperativesGateway(BonusCalcContext, _loggerMock.Object);
        }

        [Test]
        public async Task GetOperativeReturnsOperativeIfFound()
        {
            // Act
            var result = await _classUnderTest.GetOperative("123456").ConfigureAwait(false);

            // Assert
            result.Should().NotBeNull();
            result.Id.Should().Be("123456");
        }

        [Test]
        public async Task GetOperativeReturnsNullIfNotFound()
        {
            // Act
            var result = await _classUnderTest.GetOperative("MISSING").ConfigureAwait(false);

            // Assert
            result.Should().BeNull();
        }

        [Test]
        public async Task ActivatesOperativeIfArchivedOperativeFound()
        {
            // Arrange
            await ArchiveOperative("123456");

            // Act
            var result = await _classUnderTest.ActivateOperative("123456").ConfigureAwait(false);

            // Assert
            result.Should().BeTrue();

            var operative = await BonusCalcContext.Operatives.AsNoTracking().SingleAsync(o => o.Id == "123456");
            operative.IsArchived.Should().BeFalse();
            operative.Name.Should().Be("An Operative");
            operative.EmailAddress.Should().Be("test@test.gov.uk");
        }

        [Test]
        public async Task ReturnsTrueIfOperativeIsNotArchived()
        {
            // Act
            var result = await _classUnderTest.ActivateOperative("123456").ConfigureAwait(false);

            // Assert
            result.Should().BeTrue();

            var operative = await BonusCalcContext.Operatives.AsNoTracking().SingleAsync(o => o.Id == "123456");
            operative.IsArchived.Should().BeFalse();
        }

        [Test]
        public async Task ReturnsFalseAndLogsWarningIfOperativeNotFound()
        {
            // Arrange
            await ArchiveOperative("123456");

            // Act
            var result = await _classUnderTest.ActivateOperative("MISSING").ConfigureAwait(false);

            // Assert
            result.Should().BeFalse();

            var operative = await BonusCalcContext.Operatives.AsNoTracking().SingleAsync(o => o.Id == "123456");
            operative.IsArchived.Should().BeTrue();

            _loggerMock.Verify(logger => logger.Log(
                    It.Is<LogLevel>(logLevel => logLevel == LogLevel.Warning),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((@object, @type) => @object.ToString() == "Could not unarchive operative MISSING because they do not exist in bonuscalc"),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception, string>>()),
                Times.Once);
        }

        private async Task ArchiveOperative(string operativeId)
        {
            var operative = await BonusCalcContext.Operatives.SingleAsync(o => o.Id == operativeId);
            operative.IsArchived = true;
            await BonusCalcContext.SaveChangesAsync();
            BonusCalcContext.ChangeTracker.Clear();
        }
    }
}
