using UnityEngine;
using UnityEngine.AI;

namespace AbyssTools.SceneValidator.Rules
{
    public sealed class NavMeshAgentRule : IValidationRule
    {
        public string Name => "NavMesh agents";
        public string Description => "Active NavMeshAgents that are not standing on a baked NavMesh (they will not move).";

        public void Run(ValidationContext context)
        {
            bool anyAgent = false;
            bool hasNavMesh = NavMesh.CalculateTriangulation().vertices.Length > 0;

            foreach (NavMeshAgent agent in context.Components<NavMeshAgent>(onlyActive: true))
            {
                anyAgent = true;
                if (!hasNavMesh) continue;

                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                float distance = context.Settings.navMeshSnapDistance;
                // baseOffset lifts the pivot above the ground; measure from the agent's feet.
                Vector3 feet = agent.transform.position - agent.transform.up * (agent.baseOffset * agent.transform.lossyScale.y);
                if (!NavMesh.SamplePosition(feet, out _, distance, filter))
                {
                    context.Report(Severity.Error,
                        $"{ValidationContext.PathOf(agent)} is more than {distance} m away from the NavMesh for its agent type.",
                        agent);
                }
            }

            if (anyAgent && !hasNavMesh)
                context.Report(Severity.Error, "There are NavMeshAgents but no NavMesh is baked. Bake the NavMeshSurface.");
        }
    }
}
