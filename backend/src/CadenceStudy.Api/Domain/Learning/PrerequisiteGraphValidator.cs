namespace CadenceStudy.Api.Domain.Learning;

public sealed record ConceptGraphNode(
    Guid Id,
    int OrderIndex,
    IReadOnlyCollection<Guid> PrerequisiteIds);

public static class PrerequisiteGraphValidator
{
    public const int MinConceptsPerPlan = 1;
    public const int MaxConceptsPerPlan = 20;

    public static Dictionary<string, string[]> Validate(IReadOnlyList<ConceptGraphNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        var errors = new Dictionary<string, string[]>();

        if (nodes.Count is < MinConceptsPerPlan or > MaxConceptsPerPlan)
        {
            errors["Concepts"] =
                [$"A study plan must contain between {MinConceptsPerPlan} and {MaxConceptsPerPlan} concepts."];
            return errors;
        }

        var nodeMap = new Dictionary<Guid, ConceptGraphNode>(nodes.Count);
        var orderMap = new HashSet<int>();

        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            if (!nodeMap.TryAdd(node.Id, node))
            {
                errors[$"Concepts[{i}].Id"] = [$"Duplicate concept identifier '{node.Id}'."];
            }

            if (node.OrderIndex < 1)
            {
                errors[$"Concepts[{i}].OrderIndex"] = ["OrderIndex must be 1 or greater."];
            }
            else if (!orderMap.Add(node.OrderIndex))
            {
                errors[$"Concepts[{i}].OrderIndex"] = [$"Duplicate OrderIndex '{node.OrderIndex}'."];
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            var seenPrereqs = new HashSet<Guid>();

            foreach (var prereqId in node.PrerequisiteIds)
            {
                if (prereqId == node.Id)
                {
                    errors[$"Concepts[{i}].Prerequisites"] = ["A concept cannot be a prerequisite of itself."];
                    continue;
                }

                if (!seenPrereqs.Add(prereqId))
                {
                    continue;
                }

                if (!nodeMap.TryGetValue(prereqId, out var prereqNode))
                {
                    errors[$"Concepts[{i}].Prerequisites"] =
                        [$"Prerequisite '{prereqId}' does not exist in this study plan."];
                    continue;
                }

                if (prereqNode.OrderIndex >= node.OrderIndex)
                {
                    errors[$"Concepts[{i}].Prerequisites"] =
                        [$"Prerequisite '{prereqId}' must appear before concept '{node.Id}' in topological order."];
                }
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        if (HasCycle(nodeMap))
        {
            errors["Concepts"] = ["Concept prerequisites contain a cycle; the graph must be an acyclic DAG."];
        }

        return errors;
    }

    private static bool HasCycle(Dictionary<Guid, ConceptGraphNode> nodeMap)
    {
        // 0 = unvisited, 1 = visiting, 2 = visited
        var state = new Dictionary<Guid, int>(nodeMap.Count);

        bool Visit(Guid id)
        {
            if (state.TryGetValue(id, out var currentState))
            {
                return currentState == 1;
            }

            state[id] = 1;
            foreach (var prereqId in nodeMap[id].PrerequisiteIds)
            {
                if (nodeMap.ContainsKey(prereqId) && Visit(prereqId))
                {
                    return true;
                }
            }

            state[id] = 2;
            return false;
        }

        foreach (var id in nodeMap.Keys)
        {
            if (Visit(id))
            {
                return true;
            }
        }

        return false;
    }
}
