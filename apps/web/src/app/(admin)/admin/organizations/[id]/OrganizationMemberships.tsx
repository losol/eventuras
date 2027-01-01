'use client';
import { useState } from 'react';
import { useRouter } from 'next/navigation';

import { Logger } from '@eventuras/logger';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Container } from '@eventuras/ratio-ui/layout/Container';
import { Section } from '@eventuras/ratio-ui/layout/Section';

import { UserDto } from '@/lib/eventuras-sdk';

import AddMemberDrawer from './AddMemberDrawer';
import { addMember, setAdmin } from './actions';
import MemberProfile from './MemberProfile';

const logger = Logger.create({
  namespace: 'web:admin:organizations',
  context: { component: 'OrganizationMemberships' },
});

import { useToast } from '@eventuras/ratio-ui/toast';
export interface OrganizationMembershipsProps {
  organizationId: number;
  organizationName: string;
  members: UserDto[] | null;
}
/** Memberships section for an organization
 *  @see OrganizationMembershipsProps
 */
export default function OrganizationMemberships({
  organizationId,
  organizationName,
  members,
}: Readonly<OrganizationMembershipsProps>) {
  // drawer visible state
  const [isDrawerOpen, setIsDrawerOpen] = useState(false);
  const router = useRouter();
  const toast = useToast();
  // validate + call server action (receives ID from the drawer)
  const handleAddMember = async (enteredId: string) => {
    logger.debug({ organizationId, enteredId }, '[client] received from drawer');
    const trimmedUserId = enteredId?.trim();
    if (!trimmedUserId) {
      toast.error('Please enter a valid user ID');
      return;
    }
    // Check if member already exists
    const existingMember = members?.find(member => (member as any).id === trimmedUserId);
    if (existingMember) {
      toast.info('This user is already a member of the organization');
      return;
    }
    try {
      logger.debug({ organizationId, trimmedUserId }, '[client] invoking action');
      const res = await addMember(organizationId, trimmedUserId);
      logger.info(
        { organizationId, userId: trimmedUserId, result: res },
        '[client] member added successfully'
      );
      toast.success('Member added successfully!');
      // refresh data
      router.refresh();
      // close drawer
      setIsDrawerOpen(false);
    } catch (e) {
      logger.error(
        { error: e, organizationId, userId: trimmedUserId },
        '[client] failed to add member'
      );
      toast.error('Failed to add member. Please check the user ID and try again.');
    }
  };
  // close + reset
  const handleCloseDrawer = () => {
    setIsDrawerOpen(false);
  };
  // toggle Admin for a single user
  const handleToggleAdmin = async (userId: string, makeAdmin: boolean) => {
    // Find the user name for better toast messages
    const user = members?.find(member => (member as any).id === userId);
    const userName = user?.name || 'User';
    toast.info(
      makeAdmin
        ? `Granting admin privileges to ${userName}...`
        : `Removing admin privileges from ${userName}...`
    );
    try {
      logger.debug({ organizationId, userId, makeAdmin }, '[client] toggling admin status');
      await setAdmin(organizationId, userId, makeAdmin);
      logger.info({ organizationId, userId, makeAdmin }, '[client] admin status updated');
      toast.success(
        makeAdmin ? `${userName} is now an admin!` : `Admin privileges removed from ${userName}`
      );
      router.refresh();
    } catch (e) {
      logger.error(
        { error: e, organizationId, userId, makeAdmin },
        '[client] failed to toggle admin status'
      );
      toast.error(
        makeAdmin
          ? `Failed to grant admin privileges to ${userName}. Please try again.`
          : `Failed to remove admin privileges from ${userName}. Please try again.`
      );
    }
  };
  return (
    <Section>
      <Container>
        {/* header */}
        <Heading as="h2" paddingY="xs">
          Organization members
        </Heading>
        {/* open drawer */}
        <div className="mb-6">
          <Button
            onClick={() => {
              setIsDrawerOpen(true);
              toast.info('Add a new member to the organization');
            }}
          >
            Add Member
          </Button>
        </div>
        {/* list members - much cleaner now! */}
        <div className="space-y-4">
          {members?.map(user => (
            <MemberProfile
              key={(user as any).id}
              user={user}
              organizationId={organizationId}
              onToggleAdmin={handleToggleAdmin}
            />
          ))}
        </div>
        {/* add member drawer */}
        <AddMemberDrawer
          isOpen={isDrawerOpen}
          onClose={handleCloseDrawer}
          onAddMember={handleAddMember}
          organizationId={organizationId}
          organizationName={organizationName}
        />
      </Container>
    </Section>
  );
}
