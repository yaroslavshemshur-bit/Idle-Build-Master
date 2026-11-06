using IBM.Domain;
namespace IBM.Application
{
    public readonly struct CombatLifeFact
    {
        public readonly bool Down;public readonly long SimMicroseconds;public readonly GameNumber Hp,MaxHp;
        public readonly double RecoveryEta;
        public CombatLifeFact(bool down,long time,GameNumber hp,GameNumber max,double recoveryEta=0){Down=down;SimMicroseconds=time;Hp=hp;MaxHp=max;RecoveryEta=recoveryEta;}
    }
}
