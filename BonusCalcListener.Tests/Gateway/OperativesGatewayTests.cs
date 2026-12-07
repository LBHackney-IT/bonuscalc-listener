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
    }
}
