using System.Collections.Generic;

namespace TextMateSharp.Model;

public class ModelTokensChangedEvent(List<Range> ranges, ITMModel model)
{
    public List<Range> Ranges { get; private set; } = ranges;
    public ITMModel Model { get; private set; } = model;

    public ModelTokensChangedEvent(Range range, ITMModel model) :
        this([range], model)
    {
    }
}