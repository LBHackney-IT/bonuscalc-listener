using Amazon.Lambda.SQSEvents;
using BonusCalcListener.Boundary;
using BonusCalcListener.Domain;
using BonusCalcListener.Gateway.Interfaces;
using BonusCalcListener.Infrastructure;
using BonusCalcListener.Infrastructure.Exceptions;
using BonusCalcListener.UseCase;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BonusCalcListener.Tests.UseCase
{
    [TestFixture]
    public class UpdateExistingWorkOrderPayElementsUseCaseTests
    {
        private UpdateExistingWorkOrderPayElementsUseCase _sut;
        private Mock<ITimesheetGateway> _mockTimesheetGateway;
        private Mock<IMapPayElements> _mockPayElementsMapper;
        private Mock<IDbSaver> _mockDbSaver;
        private Mock<PayElement> _mockPayElement;
        private Mock<ILogger<UpdateExistingWorkOrderPayElementsUseCase>> _logger;
        private Mock<IOperativesGateway> _operativesGatewayMock;
        private Mock<IProcessedWorkOrdersGateway> _processedWorkOrdersGatewayMock;
        private Mock<IFailedWorkOrderEventsGateway> _failedWorkOrderEventsGatewayMock;
        private SQSEvent.SQSMessage _sqsMessage;
        private const string MessageId = "269698a0-e332-45bd-a13d-665e75d195cb";

        [SetUp]
        public void Setup()
        {
            _mockTimesheetGateway = new Mock<ITimesheetGateway>();
            _mockPayElementsMapper = new Mock<IMapPayElements>();
            _mockDbSaver = new Mock<IDbSaver>();
            _mockPayElement = new Mock<PayElement>();
            _logger = new Mock<ILogger<UpdateExistingWorkOrderPayElementsUseCase>>();
            _operativesGatewayMock = new Mock<IOperativesGateway>();
            _processedWorkOrdersGatewayMock = new Mock<IProcessedWorkOrdersGateway>();
            _failedWorkOrderEventsGatewayMock = new Mock<IFailedWorkOrderEventsGateway>();

            _sqsMessage = new SQSEvent.SQSMessage
            {
                MessageId = MessageId,
                Body = "{\"raw\":\"message body\"}",
                Attributes = new Dictionary<string, string> { { "MessageGroupId", "fake" } }
            };

            _operativesGatewayMock.Setup(g => g.GetOperative(It.IsAny<string>()))
                .ReturnsAsync(new Operative { Id = "123456", IsArchived = false });

            _sut = new UpdateExistingWorkOrderPayElementsUseCase(
                _mockTimesheetGateway.Object,
                _mockPayElementsMapper.Object,
                _mockDbSaver.Object,
                _logger.Object,
                _operativesGatewayMock.Object,
                _processedWorkOrdersGatewayMock.Object,
                _failedWorkOrderEventsGatewayMock.Object
                );
        }

        [Test]
        public void ShouldAddPayElementWithValidRequest()
        {
            var timesheet = BonusCalcTestDataFactory.ValidTimesheet();
            var payElements = timesheet.PayElements;
            var productivePayElement = payElements.First(pe => pe.PayElementType.Id == 301);
            var nonProductivePayElement = payElements.First(pe => pe.PayElementType.Id == 101);

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(timesheet));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.ValidMessage(), _sqsMessage));

            // Assert
            Assert.That(payElements, Contains.Item(_mockPayElement.Object));
            Assert.That(payElements, Contains.Item(nonProductivePayElement));
            Assert.That(payElements, Does.Not.Contain(productivePayElement));
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Once);
        }

        [Test]
        public void ShouldResolveFailuresForTheWorkOrderWhenProcessed()
        {
            // Arrange
            var message = BonusCalcTestDataFactory.ValidMessage();

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(BonusCalcTestDataFactory.ValidTimesheet()));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            _failedWorkOrderEventsGatewayMock.Setup(g => g.ResolveFailure(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(true);

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            _failedWorkOrderEventsGatewayMock.Verify(g => g.ResolveFailure(message.EventData.WorkOrderId, message.EventData.OperativePrn), Times.Once);
            _failedWorkOrderEventsGatewayMock.Verify(g => g.RecordFailure(It.IsAny<FailedWorkOrderEvent>()), Times.Never);
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Once);
        }

        [TestCase(PaymentType.Overtime)]
        [TestCase(PaymentType.Bonus)]
        public void WhenPaymentTypeNotCloseToBaseShouldAddPayElementWithValidRequest(PaymentType paymentType)
        {
            var timesheet = BonusCalcTestDataFactory.ValidTimesheet();
            var payElements = timesheet.PayElements;
            var productivePayElement = payElements.First(pe => pe.PayElementType.Id == 301);
            var nonProductivePayElement = payElements.First(pe => pe.PayElementType.Id == 101);

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(timesheet));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            var message = BonusCalcTestDataFactory.ValidMessage();
            message.EventData.PaymentType = paymentType;

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Once);
        }

        [TestCase("T1000")]
        [TestCase("T0001")]
        [TestCase("T1234")]
        [TestCase("T")]
        [TestCase("TTTTT")]
        public void WhenOperativeIsAgencyOperativeDoesNothing(string payrollNumber)
        {
            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            var message = BonusCalcTestDataFactory.ValidMessage();
            message.EventData.OperativePrn = payrollNumber;

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
            _logger.Verify(logger => logger.Log(
                    It.Is<LogLevel>(logLevel => logLevel == LogLevel.Information),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((@object, @type) => @object.ToString() == $"WorkOrder {message.EventData.WorkOrderId} will not be recorded because the operative is agency: {payrollNumber}" && @type.Name == "FormattedLogValues"),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception, string>>()),
                Times.Once);

            _operativesGatewayMock.Verify(m => m.GetOperative(It.IsAny<string>()), Times.Never);
            _operativesGatewayMock.Verify(m => m.ActivateOperative(It.IsAny<string>()), Times.Never);
        }

        [TestCase("B00005")]
        [TestCase("B00003")]
        [TestCase("B")]
        public void WhenOperativeIsParkingOperativeDoesNothing(string payrollNumber)
        {
            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            var message = BonusCalcTestDataFactory.ValidMessage();
            message.EventData.OperativePrn = payrollNumber;

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
            _logger.Verify(logger => logger.Log(
                    It.Is<LogLevel>(logLevel => logLevel == LogLevel.Information),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((@object, @type) => @object.ToString() == $"WorkOrder {message.EventData.WorkOrderId} will not be recorded because the operative is a parking operative: {payrollNumber}" && @type.Name == "FormattedLogValues"),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception, string>>()),
                Times.Once);

            _operativesGatewayMock.Verify(m => m.GetOperative(It.IsAny<string>()), Times.Never);
            _failedWorkOrderEventsGatewayMock.Verify(g => g.RecordFailure(It.IsAny<FailedWorkOrderEvent>()), Times.Never);
        }

        [Test]
        public void WhenJobIsSurveyingDoesNothing()
        {
            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            var message = BonusCalcTestDataFactory.ValidMessage();
            message.EventData.ContractorReference = ContractorReference.Surveying;

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
            _logger.Verify(logger => logger.Log(
                    It.Is<LogLevel>(logLevel => logLevel == LogLevel.Information),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((@object, @type) => @object.ToString() == $"WorkOrder {message.EventData.WorkOrderId} will not be recorded because it is a surveying job. ContractorReference: {ContractorReference.Surveying}; OperativePrn: {message.EventData.OperativePrn}" && @type.Name == "FormattedLogValues"),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception, string>>()),
                Times.Once);

            _operativesGatewayMock.Verify(m => m.GetOperative(It.IsAny<string>()), Times.Never);
            _failedWorkOrderEventsGatewayMock.Verify(g => g.RecordFailure(It.IsAny<FailedWorkOrderEvent>()), Times.Never);
        }

        [Test]
        public void ShouldAddPayElementWithNoAccessRequest()
        {
            var timesheet = BonusCalcTestDataFactory.ValidTimesheet();
            var payElements = timesheet.PayElements;
            var productivePayElement = payElements.First(pe => pe.PayElementType.Id == 301);
            var nonProductivePayElement = payElements.First(pe => pe.PayElementType.Id == 101);

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(timesheet));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.NoAccessMessage(), _sqsMessage));

            // Assert
            Assert.That(payElements, Contains.Item(_mockPayElement.Object));
            Assert.That(payElements, Contains.Item(nonProductivePayElement));
            Assert.That(payElements, Does.Not.Contain(productivePayElement));
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Once);
        }

        [Test]
        public void ShouldNotAddPayElementWithCancelledRequest()
        {
            var timesheet = BonusCalcTestDataFactory.ValidTimesheet();
            var payElements = timesheet.PayElements;
            var productivePayElement = payElements.First(pe => pe.PayElementType.Id == 301);
            var nonProductivePayElement = payElements.First(pe => pe.PayElementType.Id == 101);

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(timesheet));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.CancelledMessage(), _sqsMessage));

            // Assert
            Assert.That(payElements, Does.Not.Contain(_mockPayElement.Object));
            Assert.That(payElements, Contains.Item(nonProductivePayElement));
            Assert.That(payElements, Does.Not.Contain(productivePayElement));
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Once);
        }

        [Test]
        public void ShouldNotAddPayElementWithPaymentTypeCloseToBase()
        {
            var timesheet = BonusCalcTestDataFactory.ValidTimesheet();
            var payElements = timesheet.PayElements;
            var productivePayElement = payElements.First(pe => pe.PayElementType.Id == 301);
            var nonProductivePayElement = payElements.First(pe => pe.PayElementType.Id == 101);

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(timesheet));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            var message = BonusCalcTestDataFactory.ValidMessage();
            message.EventData.PaymentType = PaymentType.CloseToBase;

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
        }

        [Test]
        public void ShouldNotAddPayElementWithUnknownRequest()
        {
            var timesheet = BonusCalcTestDataFactory.ValidTimesheet();
            var payElements = timesheet.PayElements;
            var productivePayElement = payElements.First(pe => pe.PayElementType.Id == 301);
            var nonProductivePayElement = payElements.First(pe => pe.PayElementType.Id == 101);

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(timesheet));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.UnknownMessage(), _sqsMessage));

            // Assert
            Assert.That(payElements, Does.Not.Contain(_mockPayElement.Object));
            Assert.That(payElements, Contains.Item(nonProductivePayElement));
            Assert.That(payElements, Does.Not.Contain(productivePayElement));
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Once);
        }

        [Test]
        public void ShouldNotAddPayElementWithOldRequest()
        {
            var timesheet = BonusCalcTestDataFactory.ValidTimesheet();
            var payElements = timesheet.PayElements;
            var productivePayElement = payElements.First(pe => pe.PayElementType.Id == 301);
            var nonProductivePayElement = payElements.First(pe => pe.PayElementType.Id == 101);

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(timesheet));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.OldMessage(), _sqsMessage));

            // Assert
            Assert.That(payElements, Does.Not.Contain(_mockPayElement.Object));
            Assert.That(payElements, Contains.Item(nonProductivePayElement));
            Assert.That(payElements, Contains.Item(productivePayElement));
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
        }

        [Test]
        public void ShouldNotAddAnyPayElementsIfTimesheetCannotBeFound()
        {
            // Arrange
            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(null));

            _mockDbSaver.Setup(db => db.SaveChangesAsync())
                .Verifiable();

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.ValidMessage(), _sqsMessage));

            // Assert
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
        }

        [Test]
        public void ShouldRecordFailureIfTimesheetCannotBeFound()
        {
            // Arrange
            var message = BonusCalcTestDataFactory.ValidMessage();

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(null));

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            VerifyFailureRecorded(message, FailedWorkOrderEventReason.TimesheetNotFound);
            _failedWorkOrderEventsGatewayMock.Verify(g => g.ResolveFailure(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void ShouldRecordFailureIfOperativeDoesNotExist()
        {
            // Arrange
            var message = BonusCalcTestDataFactory.ValidMessage();

            _operativesGatewayMock.Setup(g => g.GetOperative(It.IsAny<string>()))
                .ReturnsAsync((Operative) null);

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            VerifyFailureRecorded(message, FailedWorkOrderEventReason.OperativeNotFound);
            _failedWorkOrderEventsGatewayMock.Verify(g => g.ResolveFailure(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
            _mockTimesheetGateway.Verify(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime?>()), Times.Never);
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
        }

        [Test]
        public void ShouldNotUnarchiveOperativeIfNotArchived()
        {
            // Arrange
            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(BonusCalcTestDataFactory.ValidTimesheet()));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.ValidMessage(), _sqsMessage));

            // Assert
            _operativesGatewayMock.Verify(g => g.ActivateOperative(It.IsAny<string>()), Times.Never);
        }

        [Test]
        public void ShouldUnarchiveOperativeAndAddPayElementIfArchivedOperativeHasTimesheet()
        {
            // Arrange
            var timesheet = BonusCalcTestDataFactory.ValidTimesheet();
            var message = BonusCalcTestDataFactory.ValidMessage();

            _operativesGatewayMock.Setup(g => g.GetOperative(It.IsAny<string>()))
                .ReturnsAsync(new Operative { Id = "123456", IsArchived = true });

            _operativesGatewayMock.Setup(g => g.ActivateOperative(It.IsAny<string>()))
                .Returns(Task.CompletedTask);

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(timesheet));

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            _operativesGatewayMock.Verify(g => g.ActivateOperative(message.EventData.OperativePrn), Times.Once);
            Assert.That(timesheet.PayElements, Contains.Item(_mockPayElement.Object));
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Once);
        }

        [Test]
        public void ShouldThrowIfUnarchivingOperativeFails()
        {
            // Arrange
            _operativesGatewayMock.Setup(g => g.GetOperative(It.IsAny<string>()))
                .ReturnsAsync(new Operative { Id = "123456", IsArchived = true });

            _operativesGatewayMock.Setup(g => g.ActivateOperative(It.IsAny<string>()))
                .ThrowsAsync(new InvalidOperationException("Database unavailable"));

            // Act & Assert
            Assert.ThrowsAsync<InvalidOperationException>(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.ValidMessage(), _sqsMessage));
            _failedWorkOrderEventsGatewayMock.Verify(g => g.ResolveFailure(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
        }

        [Test]
        public void ShouldUnarchiveOperativeAndRecordFailureIfArchivedOperativeHasNoTimesheet()
        {
            // Arrange
            var message = BonusCalcTestDataFactory.ValidMessage();

            _operativesGatewayMock.Setup(g => g.GetOperative(It.IsAny<string>()))
                .ReturnsAsync(new Operative { Id = "123456", IsArchived = true });

            _operativesGatewayMock.Setup(g => g.ActivateOperative(It.IsAny<string>()))
                .Returns(Task.CompletedTask);

            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(null));

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            _operativesGatewayMock.Verify(g => g.ActivateOperative(message.EventData.OperativePrn), Times.Once);
            VerifyFailureRecorded(message, FailedWorkOrderEventReason.TimesheetNotFound);
            _failedWorkOrderEventsGatewayMock.Verify(g => g.ResolveFailure(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
        }

        [Test]
        public void ShouldRecordProcessedEventWhenPayElementsAreUpdated()
        {
            // Arrange
            var message = BonusCalcTestDataFactory.ValidMessage();
            SetupValidTimesheet();

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(message, _sqsMessage));

            // Assert
            _processedWorkOrdersGatewayMock.Verify(g => g.RecordProcessedEvent(message), Times.Once);
            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Once);
        }

        [Test]
        public void ShouldNotRecordProcessedEventIfTimesheetCannotBeFound()
        {
            // Arrange
            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .Returns(Task.FromResult<Timesheet>(null));

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.ValidMessage(), _sqsMessage));

            // Assert
            _processedWorkOrdersGatewayMock.Verify(g => g.RecordProcessedEvent(It.IsAny<EntityEventSns>()), Times.Never);
        }

        [Test]
        public void ShouldNotRecordFailureWhenPayElementsAreUpdated()
        {
            // Arrange
            SetupValidTimesheet();

            // Act
            Assert.DoesNotThrowAsync(() => _sut.ProcessMessageAsync(BonusCalcTestDataFactory.ValidMessage(), _sqsMessage));

            // Assert
            _failedWorkOrderEventsGatewayMock.Verify(g => g.RecordFailure(It.IsAny<FailedWorkOrderEvent>()), Times.Never);
        }

        private void VerifyFailureRecorded(EntityEventSns message, string failureReason)
        {
            _failedWorkOrderEventsGatewayMock.Verify(g => g.RecordFailure(It.Is<FailedWorkOrderEvent>(f =>
                f.WorkOrderId == message.EventData.WorkOrderId &&
                f.OperativeId == message.EventData.OperativePrn &&
                f.FailureReason == failureReason &&
                f.EventId == message.Id &&
                f.SqsMessageId == _sqsMessage.MessageId &&
                f.MessageGroupId == "fake" &&
                f.MessageBody == _sqsMessage.Body)), Times.Once);

            _mockDbSaver.Verify(db => db.SaveChangesAsync(), Times.Never);
        }

        private void SetupValidTimesheet()
        {
            _mockTimesheetGateway.Setup(tsg => tsg.GetCurrentTimeSheetForOperative(It.IsAny<string>(), It.IsAny<DateTime>()))
                .ReturnsAsync(BonusCalcTestDataFactory.ValidTimesheet());

            _mockPayElementsMapper.Setup(pem => pem.BuildPayElement(It.IsAny<WorkOrderOperativeSmvData>()))
                .Returns(_mockPayElement.Object);
        }
    }
}
