using LargeFileSorting.Application.Records;

namespace LargeFileSorting.Application.Generation;

public interface IGenerationOutput : IDisposable
{
    void Write(Record record);
    void Publish();
}
